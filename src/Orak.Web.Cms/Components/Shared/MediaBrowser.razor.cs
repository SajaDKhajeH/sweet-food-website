using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Orak.Modules.Media.Services;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>
/// The media library: upload, search and the images themselves. The library page opens an image that is clicked, the
/// picker selects it. Everything here shares the database context of the page, so one thing happens at a time.
/// </summary>
public sealed partial class MediaBrowser : IDisposable
{
    private static readonly TimeSpan PauseCheck = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _closed = new();
    private readonly List<MediaUpload> _uploads = [];

    private MediaPage? _page;
    private MediaStorageUse? _storage;
    private string? _error;
    private string? _search;
    private int _pageNumber = 1;
    private int _inputKey;
    private bool _asList;
    private bool _onlyUndescribed;
    private bool _uploading;
    private bool _stale;
    private Task _load = Task.CompletedTask;

    [Parameter]
    public EventCallback<MediaItem> ItemClicked { get; set; }

    /// <summary>For a picker: which images are marked. They can then be clicked during an upload too.</summary>
    [Parameter]
    public Func<Guid, bool>? IsSelected { get; set; }

    /// <summary>An image that has just been added.</summary>
    [Parameter]
    public EventCallback<MediaItem> Uploaded { get; set; }

    /// <summary>True from the start of the uploads to their end, for the parent to leave the database alone.</summary>
    [Parameter]
    public EventCallback<bool> UploadingChanged { get; set; }

    private int PageCount =>
        (_page!.TotalCount + MediaLibraryLimits.PageSize - 1) / MediaLibraryLimits.PageSize;

    public void Dispose()
    {
        _closed.Cancel();
        _closed.Dispose();
    }

    /// <summary>Reads the current page again, after the parent has changed something.</summary>
    public Task ReloadAsync()
    {
        // The search can change while the last list is still being read. The reading under way then goes once more.
        _stale = true;
        if (_load.IsCompleted)
        {
            _load = LoadWhileStaleAsync();
        }

        return _load;
    }

    protected override Task OnInitializedAsync() => ReloadAsync();

    private async Task LoadWhileStaleAsync()
    {
        using var progress = Progress.Start();
        try
        {
            while (_stale)
            {
                _stale = false;
                await LoadAsync();
            }
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
            // The page was closed.
            return;
        }

        StateHasChanged();
    }

    private async Task LoadAsync()
    {
        _error = null;
        var page = await Library.ListAsync(_search, _pageNumber, _closed.Token, _onlyUndescribed);
        if (page.IsSuccess && page.Value is { Items.Count: 0, TotalCount: > 0 } && _pageNumber > 1)
        {
            // The last image of the last page was deleted.
            _pageNumber = (page.Value.TotalCount + MediaLibraryLimits.PageSize - 1) / MediaLibraryLimits.PageSize;
            page = await Library.ListAsync(_search, _pageNumber, _closed.Token, _onlyUndescribed);
        }

        if (!page.IsSuccess)
        {
            _error = L[page.Error!.MessageKey];
            return;
        }

        _page = page.Value;
        var storage = await Library.GetStorageUseAsync(_closed.Token);
        _storage = storage.IsSuccess ? storage.Value : null;
    }

    private Task SearchAsync(string? search)
    {
        _search = search;
        _pageNumber = 1;
        return ReloadAsync();
    }

    private Task FilterAsync(bool onlyUndescribed)
    {
        _onlyUndescribed = onlyUndescribed;
        _pageNumber = 1;
        return ReloadAsync();
    }

    private Task GoToAsync(int page)
    {
        _pageNumber = page;
        return ReloadAsync();
    }

    private async Task ClickAsync(MediaItem item)
    {
        // What the parent does with it may need the database.
        await _load;
        await ItemClicked.InvokeAsync(item);
    }

    private async Task UploadAsync(InputFileChangeEventArgs change)
    {
        if (_uploading || change.FileCount == 0)
        {
            return;
        }

        _uploads.Clear();
        _uploads.AddRange(change.GetMultipleFiles(change.FileCount).Select(file => new MediaUpload(file)));

        // The new images come first in the list that is not searched.
        _search = null;
        _onlyUndescribed = false;
        _pageNumber = 1;
        _uploading = true;
        await UploadingChanged.InvokeAsync(true);
        try
        {
            await _load;
            foreach (var upload in _uploads)
            {
                if (await SendAsync(upload) is not { } id)
                {
                    continue;
                }

                await ReloadAsync();
                if (_page?.Items.FirstOrDefault(item => item.Id == id) is { } added)
                {
                    await Uploaded.InvokeAsync(added);
                }
            }

            if (_uploads.TrueForAll(upload => upload.State == MediaUploadState.Done))
            {
                _uploads.Clear();
            }
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
            // The page was closed.
            return;
        }
        finally
        {
            _uploading = false;

            // A new input, because the old one says nothing when the same file is chosen again.
            _inputKey++;
            await UploadingChanged.InvokeAsync(false);
        }
    }

    /// <returns>The asset id, or null when the file was refused; the upload then says why.</returns>
    private async Task<Guid?> SendAsync(MediaUpload upload)
    {
        while (true)
        {
            upload.State = MediaUploadState.Sending;
            upload.Percent = 0;
            StateHasChanged();
            try
            {
                // The service enforces the size, whatever the browser claims.
                await using var content = new ProgressStream(
                    upload.File.OpenReadStream(long.MaxValue, _closed.Token), read => ShowProgress(upload, read));
                var result = await MediaService.UploadAsync(upload.File.Name, content, _closed.Token);
                if (result.IsSuccess)
                {
                    upload.State = MediaUploadState.Done;
                    return result.Value;
                }

                if (!MediaLibraryLimits.IsUploadPause(result.Error!))
                {
                    Fail(upload, L[result.Error!.MessageKey]);
                    return null;
                }
            }
            catch (Exception e) when (e is IOException or JSException or TimeoutException)
            {
                // The file was moved or the connection broke. The others may still arrive.
                Logger.LogError(e, "An upload to the media library failed");
                Fail(upload, L["Cms.Media.UploadBroken"]);
                return null;
            }

            upload.State = MediaUploadState.Paused;
            StateHasChanged();
            await Task.Delay(PauseCheck, Clock, _closed.Token);
        }
    }

    private void ShowProgress(MediaUpload upload, long read)
    {
        var percent = (int)Math.Min(100, read * 100 / Math.Max(1, upload.File.Size));

        // A large file arrives in hundreds of pieces; each picture of the page is a message to the browser.
        if (percent == 100 ? upload.Percent < 100 : percent >= upload.Percent + 5)
        {
            upload.Percent = percent;
            StateHasChanged();
        }
    }

    private static void Fail(MediaUpload upload, string error)
    {
        upload.State = MediaUploadState.Failed;
        upload.Error = error;
    }

    private string? Pressed(MediaItem item) => IsSelected?.Invoke(item.Id) switch
    {
        true => "true",
        false => "false",
        null => null,
    };
}
