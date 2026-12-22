using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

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

    /// <summary>Changed in place.</summary>
    [Parameter, EditorRequired]
    public List<Guid> Images { get; set; } = [];

    [Parameter, EditorRequired]
    public int MaxCount { get; set; }

    /// <summary>What to say about the files that <see cref="MaxCount"/> leaves out.</summary>
    [Parameter, EditorRequired]
    public string TooManyText { get; set; } = string.Empty;

    /// <summary>True from the start of an upload to its end, for the form to wait with saving.</summary>
    [Parameter]
    public EventCallback<bool> UploadingChanged { get; set; }

    [Parameter]
    public string? Help { get; set; }

    /// <summary>The form's own complaint about the images, if any.</summary>
    [Parameter]
    public string? ErrorText { get; set; }

    /// <summary>For the form to say that something else is going on: uploads share its database context.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? Attributes { get; set; }

    private bool IsFull => Images.Count >= MaxCount;

    private bool IsBusy => _uploading || Disabled;

    public void Dispose()
    {
        _closed.Cancel();
        _closed.Dispose();
    }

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
                var result = await MediaService.UploadAsync(file.Name, content, _closed.Token);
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

    private void Move(int from, int to) => (Images[from], Images[to]) = (Images[to], Images[from]);

    private Task SetUploadingAsync(bool uploading)
    {
        _uploading = uploading;
        return UploadingChanged.InvokeAsync(uploading);
    }
}
