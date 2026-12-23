using System.Security.Claims;
using Microsoft.AspNetCore.Components.Routing;
using MudBlazor;

namespace Orak.Web.Cms.Components.Help;

/// <summary>
/// Opens the help over the page that is shown, so that nothing typed there is lost. One per circuit.
/// </summary>
public sealed class HelpSheet(IDialogService dialogs)
{
    private bool _isOpen;

    /// <param name="user">Who asks: nobody sees help for what they may not do.</param>
    /// <param name="slug">A topic to open at once instead of those of the page.</param>
    /// <returns>Finished when it is closed.</returns>
    public async Task ShowAsync(ClaimsPrincipal user, string? slug = null)
    {
        if (_isOpen)
        {
            return;
        }

        _isOpen = true;
        try
        {
            var dialog = await dialogs.ShowAsync<HelpPanel>(
                null,
                new DialogParameters<HelpPanel> { { p => p.User, user }, { p => p.Slug, slug } },
                new DialogOptions { FullWidth = true, MaxWidth = MaxWidth.ExtraSmall });
            await dialog.Result;
        }
        finally
        {
            _isOpen = false;
        }
    }

    /// <summary>The back button of a phone was pressed for the help and not for the page below it.</summary>
    public bool Takes(LocationChangingContext context) => _isOpen && !context.IsNavigationIntercepted;
}
