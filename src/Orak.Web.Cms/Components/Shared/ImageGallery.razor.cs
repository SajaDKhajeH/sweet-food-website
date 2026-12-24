using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Orak.SharedKernel.Results;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>
/// The images of a form in their order, from files or from the library. Chosen files are stored at once, one after the other, and their asset ids
/// added to the list; the form decides with its own save whether the ids are used.
/// </summary>
public sealed partial class ImageGallery : IDisposable
{
    private readonly CancellationTokenSource _closed = new();
    private readonly List<string> _uploadErrors = [];

    private bool _uploading;
    private int? _dragged;
    private int? _over;

    [CascadingParameter]
    private FormErrors? Errors { get; set; }

    /// <summary>Changed in place.</summary>
    [Parameter, EditorRequired]
    public List<Guid> Images { get; set; } = [];

    [Parameter, EditorRequired]
    public int MaxCount { get; set; }

    /// <summary>What to say about the files that <see cref="MaxCount"/> leaves out.</summary>
    [Parameter, EditorRequired]
    public string TooManyText { get; set; } = string.Empty;

    /// <summary>
    /// For images that do not belong into the library: what stores one instead. There is no choice from the library then, and
    /// no cover.
    /// </summary>
    [Parameter]
    public Func<string, Stream, CancellationToken, Task<Result<Guid>>>? Store { get; set; }

    /// <summary>Where an image is, by its id and size.</summary>
    [Parameter]
    public Func<Guid, string, string> AddressOf { get; set; } = MediaEndpoint.AddressOf;

    /// <summary>True from the start of an upload to its end, for the form to wait with saving.</summary>
    [Parameter]
    public EventCallback<bool> UploadingChanged { get; set; }

    [Parameter]
    public string? Help { get; set; }

    /// <summary>The property of the form, as a service names it.</summary>
    [Parameter, EditorRequired]
    public string Field { get; set; } = string.Empty;

    /// <summary>What the images are called in a list of errors.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = string.Empty;

    /// <summary>For the form to say that something else is going on: uploads share its database context.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    private bool IsFull => Images.Count >= MaxCount;

    private bool IsBusy => _uploading || Disabled;

    public void Dispose()
    {
        _closed.Cancel();
        _closed.Dispose();
    }

    protected override void OnParametersSet() => Errors?.Name(Field, Label);

    private async Task UploadAsync(IReadOnlyList<IBrowserFile>? files)
    {
        if (files is null or { Count: 0 } || IsBusy)
        {
            return;
        }

        _uploadErrors.Clear();
        await SetUploadingAsync(true);
        try
        {
            foreach (var file in files)
            {
                if (IsFull)
                {
                    _uploadErrors.Add(TooManyText);
                    break;
                }

                // The service enforces the size, whatever the browser claims.
                await using var content = file.OpenReadStream(long.MaxValue, _closed.Token);
                var result = await (Store ?? MediaService.UploadAsync)(file.Name, content, _closed.Token);
                if (result.IsSuccess)
                {
                    Images.Add(result.Value);
                }
                else
                {
                    _uploadErrors.Add(L["Cms.Images.UploadFailed", file.Name, L[result.Error!.MessageKey].Value]);
                }

                StateHasChanged();
            }
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
            // The page was closed.
            return;
        }
        catch (Exception e) when (e is IOException or JSException or TimeoutException)
        {
            // The files were moved or the connection broke. The rest of the form is still there.
            Logger.LogError(e, "The upload of images failed");
            _uploadErrors.Add(L["Cms.Media.UploadBroken"]);
        }
        finally
        {
            await SetUploadingAsync(false);
        }
    }

    private async Task PickAsync()
    {
        _uploadErrors.Clear();
        var chosen = await MediaPicker.OpenAsync(Dialogs, L["Cms.Image.Library"], MaxCount - Images.Count);

        // One that is here already stays where it is.
        Images.AddRange(chosen.Select(image => image.Id).Except(Images));
    }

    private void Move(int from, int to)
    {
        var image = Images[from];
        Images.RemoveAt(from);
        Images.Insert(to, image);
    }

    private void Drop(int place)
    {
        var dragged = _dragged;
        _dragged = _over = null;
        if (dragged is { } from && from != place && !IsBusy)
        {
            Move(from, place);
        }
    }

    // Without a question, because it can be taken back.
    private void Remove(int index)
    {
        var image = Images[index];
        Images.RemoveAt(index);
        UndoNotice.Show(Snackbar, L, L["Cms.Images.Removed"], () => InvokeAsync(() =>
        {
            if (!Images.Contains(image) && !IsFull)
            {
                Images.Insert(Math.Min(index, Images.Count), image);
                StateHasChanged();
            }
        }));
    }

    private Task SetUploadingAsync(bool uploading)
    {
        _uploading = uploading;
        return UploadingChanged.InvokeAsync(uploading);
    }
}
