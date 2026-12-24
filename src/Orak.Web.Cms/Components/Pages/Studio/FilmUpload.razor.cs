using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Orak.Modules.Studio.Services;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Studio;

public sealed partial class FilmUpload : IDisposable
{
    private CancellationTokenSource? _upload;
    private bool _uploading;
    private int _percent;
    private string? _error;

    [CascadingParameter]
    private FormErrors? Errors { get; set; }

    [Parameter]
    public FilmFile? File { get; set; }

    [Parameter]
    public EventCallback<FilmFile?> FileChanged { get; set; }

    /// <summary>The film whose stored file can be watched; null when there is none.</summary>
    [Parameter]
    public Guid? Stored { get; set; }

    /// <summary>True from the start of an upload to its end, for the form to wait with saving.</summary>
    [Parameter]
    public EventCallback<bool> UploadingChanged { get; set; }

    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The property of the form, as a service names it.</summary>
    [Parameter, EditorRequired]
    public string Field { get; set; } = string.Empty;

    [Parameter, EditorRequired]
    public string Label { get; set; } = string.Empty;

    public void Dispose()
    {
        _upload?.Cancel();
        _upload?.Dispose();
    }

    protected override void OnParametersSet() => Errors?.Name(Field, Label);

    private async Task UploadAsync(IBrowserFile? file)
    {
        if (file is null || _uploading)
        {
            return;
        }

        (_error, _percent, _uploading) = (null, 0, true);
        _upload?.Dispose();
        var cancellation = _upload = new CancellationTokenSource();
        await UploadingChanged.InvokeAsync(true);
        try
        {
            // The service enforces the size, whatever the browser claims.
            await using var content = new ProgressStream(file.OpenReadStream(long.MaxValue, cancellation.Token), read => Report(read, file.Size));
            var result = await FilmArchive.UploadAsync(content, cancellation.Token);
            if (result.IsSuccess)
            {
                Errors?.Clear(Field);
                await FileChanged.InvokeAsync(result.Value);
            }
            else
            {
                _error = L[result.Error!.MessageKey];
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // The user gave it up, or closed the page.
        }
        catch (Exception e) when (e is IOException or JSException or TimeoutException)
        {
            // The file was moved or the connection broke. The rest of the form is still there.
            Logger.LogError(e, "The upload of a film failed");
            _error = L["Cms.Film.UploadBroken"];
        }
        finally
        {
            _uploading = false;
            await UploadingChanged.InvokeAsync(false);
        }
    }

    private void Cancel() => _upload?.Cancel();

    private void Report(long read, long size)
    {
        var percent = size > 0 ? (int)Math.Min(100, read * 100 / size) : 0;
        if (percent != _percent)
        {
            _percent = percent;
            _ = InvokeAsync(StateHasChanged);
        }
    }
}
