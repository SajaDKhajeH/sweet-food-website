using MudBlazor;

namespace Orak.Web.Cms.Components.Layout;

/// <summary>
/// The look of the panel (DESIGN-SYSTEM.md §7). Every colour that carries text has a contrast of at least 4.5 to 1 with
/// white, which a test checks.
/// </summary>
public static class CmsTheme
{
    // Placeholder brand colour (neutral indigo) until brand work exists.
    public const string Primary = "#3f51b5";
    public const string PlatformBar = "#7a1f3d";
    public const string Success = "#1b6e2f";
    public const string Warning = "#8a4b00";
    public const string Info = "#0b5394";
    public const string Error = "#b3261e";

    private static readonly string[] Fonts = ["Vazirmatn", "system-ui", "sans-serif"];

    public static MudTheme With(string barColor) => new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = Primary,
            AppbarBackground = barColor,
            Success = Success,
            SuccessDarken = Success,
            Warning = Warning,
            WarningDarken = Warning,
            Info = Info,
            InfoDarken = Info,
            Error = Error,
            ErrorDarken = Error,
            TextSecondary = "#55565c",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Fonts },
            Caption = new CaptionTypography { FontSize = "0.8125rem", LetterSpacing = "normal" },
        },
    };
}
