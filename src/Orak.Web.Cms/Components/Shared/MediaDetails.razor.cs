using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Media.Services;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>One image of the library: its description, what shows it, and its deletion.</summary>
public sealed partial class MediaDetails
{
    private IReadOnlyList<MediaUse>? _uses;
    private string? _altText;
    private string? _error;

    // From the start: the uses are read first.
    private bool _busy = true;

    [CascadingParameter]
    private IMudDialogInstance Dialog { get; set; } = null!;

    [Parameter, EditorRequired]
    public MediaItem Item { get; set; } = null!;

    /// <returns>Whether the image was changed or deleted.</returns>
    public static async Task<bool> OpenAsync(IDialogService dialogs, MediaItem item)
    {
        var dialog = await dialogs.ShowAsync<MediaDetails>(
            item.FileName,
            new DialogParameters<MediaDetails> { { d => d.Item, item } },
            new DialogOptions { MaxWidth = MaxWidth.Medium, FullWidth = true, BackdropClick = false });
        return await dialog.Result is { Canceled: false };
    }

    protected override async Task OnInitializedAsync()
    {
        _altText = Item.AltText;
        await LoadUsesAsync();
        _busy = false;
    }

    private async Task LoadUsesAsync()
    {
        var uses = await Library.GetUsesAsync(Item.Id, CancellationToken.None);
        if (uses.IsSuccess)
        {
            _uses = uses.Value;
        }
        else
        {
            _error = L[uses.Error!.MessageKey];
        }
    }

    private async Task SaveAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _error = null;
        try
        {
            var result = await Library.DescribeAsync(Item.Id, _altText, CancellationToken.None);
            if (result.IsSuccess)
            {
                Snackbar.Add(L["Cms.Form.Saved"].Value, Severity.Success);
                Dialog.Close(DialogResult.Ok(true));
            }
            else
            {
                _error = L[result.Error!.MessageKey];
            }
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task DeleteAsync()
    {
        var confirmed = await Dialogs.ShowMessageBoxAsync(
            L["Cms.Media.DeleteTitle"],
            L["Cms.Media.DeleteQuestion", Item.FileName],
            yesText: L["Cms.Form.Delete"],
            cancelText: L["Cms.Form.Cancel"]);
        if (confirmed != true || _busy)
        {
            return;
        }

        _busy = true;
        try
        {
            var result = await Library.DeleteAsync(Item.Id, CancellationToken.None);
            if (result.IsSuccess)
            {
                Snackbar.Add(L["Cms.Form.Deleted"].Value, Severity.Success);
                Dialog.Close(DialogResult.Ok(true));
                return;
            }

            // Somebody may have used it since the dialog was opened.
            Snackbar.Add(L[result.Error!.MessageKey].Value, Severity.Error);
            await LoadUsesAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    private void Close() => Dialog.Cancel();
}
