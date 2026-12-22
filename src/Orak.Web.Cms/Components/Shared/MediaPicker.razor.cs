using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Media.Services;
using Orak.SharedKernel.Text;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>
/// Chooses images of the library for a form, or uploads them there first. It stays open during an upload, because the
/// form behind it shares the database context.
/// </summary>
public sealed partial class MediaPicker
{
    // In the order of choosing, which is the order the form gets them in.
    private readonly List<MediaItem> _chosen = [];

    private string? _altText;
    private string? _message;
    private bool _uploading;
    private bool _busy;

    [CascadingParameter]
    private IMudDialogInstance Dialog { get; set; } = null!;

    [Parameter]
    public int MaxCount { get; set; } = 1;

    /// <summary>For an image inside a text: it has to be described before it can be used. Only for one image.</summary>
    [Parameter]
    public bool RequireAltText { get; set; }

    private bool NeedsAltText => RequireAltText && _chosen is [{ AltText.Length: 0 }];

    /// <returns>What was chosen; nothing when the dialog was left.</returns>
    public static async Task<IReadOnlyList<MediaItem>> OpenAsync(
        IDialogService dialogs, string title, int maxCount = 1, bool requireAltText = false)
    {
        var dialog = await dialogs.ShowAsync<MediaPicker>(
            title,
            new DialogParameters<MediaPicker> { { d => d.MaxCount, maxCount }, { d => d.RequireAltText, requireAltText } },
            new DialogOptions
            {
                MaxWidth = MaxWidth.Large,
                FullWidth = true,
                BackdropClick = false,
                CloseOnEscapeKey = false,
            });
        return await dialog.Result is { Canceled: false, Data: IReadOnlyList<MediaItem> chosen } ? chosen : [];
    }

    private void Toggle(MediaItem item)
    {
        _message = null;
        if (_chosen.RemoveAll(chosen => chosen.Id == item.Id) == 0)
        {
            Add(item);
        }
    }

    private void Add(MediaItem item)
    {
        if (MaxCount == 1)
        {
            _chosen.Clear();
            _altText = null;
        }

        if (_chosen.Count >= MaxCount)
        {
            _message = L["Cms.Media.PickLimit", FaDigits.ToPersian(MaxCount)];
            return;
        }

        _chosen.Add(item);
    }

    private async Task ConfirmAsync()
    {
        if (_busy)
        {
            return;
        }

        if (NeedsAltText)
        {
            _busy = true;
            try
            {
                var described = await Library.DescribeAsync(_chosen[0].Id, _altText, CancellationToken.None);
                if (!described.IsSuccess)
                {
                    _message = L[described.Error!.MessageKey];
                    return;
                }

                _chosen[0] = _chosen[0] with { AltText = described.Value };
            }
            finally
            {
                _busy = false;
            }
        }

        Dialog.Close(DialogResult.Ok<IReadOnlyList<MediaItem>>([.. _chosen]));
    }

    private void Close() => Dialog.Cancel();
}
