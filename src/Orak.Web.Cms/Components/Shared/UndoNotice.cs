using Microsoft.Extensions.Localization;
using MudBlazor;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>Says that something was taken out of a form, and offers to put it back.</summary>
internal static class UndoNotice
{
    public static void Show(ISnackbar snackbar, IStringLocalizer<SharedResource> localizer, string text, Func<Task> undo) =>
        snackbar.Add(text, Severity.Info, options =>
        {
            options.Action = localizer["Cms.List.Undo"];
            options.ActionVariant = Variant.Text;
            options.ActionColor = Color.Inherit;
            options.VisibleStateDuration = 10_000;

            // The form it belongs to is gone after that.
            options.CloseAfterNavigation = true;
            options.OnClick = _ => undo();
        });
}
