using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>
/// One image of a form, from a file or from the library. A chosen file is stored at once and gives the form its asset id; the form decides with its
/// own save whether the id is used.
/// </summary>
public sealed partial class ImageUpload : IDisposable
{
    private readonly CancellationTokenSource _closed = new();

    private bool _uploading;
    private string? _uploadError;

    [CascadingParameter]
    private FormErrors? Errors { get; set; }

    [Parameter]
    public Guid? Value { get; set; }

    [Parameter]
    public EventCallback<Guid?> ValueChanged { get; set; }

    /// <summary>True from the start of an upload to its end, for the form to wait with saving.</summary>
    [Parameter]
    public EventCallback<bool> UploadingChanged { get; set; }

    [Parameter, EditorRequired]
    public string Label { get; set; } = string.Empty;

    [Parameter]
    public string? Help { get; set; }

    /// <summary>The property of the form, as a service names it.</summary>
    [Parameter, EditorRequired]
    public string Field { get; set; } = string.Empty;

    [Parameter]
    public string? Class { get; set; }

    /// <summary>What the site shows while no image is chosen.</summary>
    [Parameter]
    public RenderFragment? Default { get; set; }

    /// <summary>For the button that goes back to that.</summary>
    [Parameter]
    public string? RemoveText { get; set; }

    /// <summary>For the form to say that something else is going on: uploads share its database context.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    private bool IsBusy => _uploading || Disabled;

    public void Dispose()
    {
        _closed.Cancel();
        _closed.Dispose();
    }

    protected override void OnParametersSet() => Errors?.Name(Field, Label);

    private async Task UploadAsync(IBrowserFile? file)
    {
        if (file is null || IsBusy)
        {
            return;
        }

        await SetUploadingAsync(true);
        _uploadError = null;
        try
        {
            // The service enforces the size, whatever the browser claims.
            await using var content = file.OpenReadStream(long.MaxValue, _closed.Token);
            var result = await MediaService.UploadAsync(file.Name, content, _closed.Token);
            if (result.IsSuccess)
            {
                await ValueChanged.InvokeAsync(result.Value);
            }
            else
            {
                _uploadError = L[result.Error!.MessageKey];
            }
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
            // The page was closed.
            return;
        }
        catch (Exception e) when (e is IOException or JSException or TimeoutException)
        {
            // The file was moved or the connection broke. The rest of the form is still there.
            Logger.LogError(e, "The upload of an image failed");
            _uploadError = L["Cms.Media.UploadBroken"];
        }
        finally
        {
            await SetUploadingAsync(false);
        }
    }

    private async Task PickAsync()
    {
        _uploadError = null;
        if (await MediaPicker.OpenAsync(Dialogs, L["Cms.Image.Library"]) is [var image])
        {
            await ValueChanged.InvokeAsync(image.Id);
        }
    }

    private Task RemoveAsync()
    {
        _uploadError = null;
        return ValueChanged.InvokeAsync(null);
    }

    private Task SetUploadingAsync(bool uploading)
    {
        _uploading = uploading;
        return UploadingChanged.InvokeAsync(uploading);
    }
}
