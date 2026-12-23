using System.Globalization;
using System.Text.RegularExpressions;
using Orak.Web.Cms.Components.Layout;
using Orak.Web.Cms.Components.Shared;

namespace Orak.ComponentTests;

/// <summary>Text of the panel can be read: 4.5 to 1, as WCAG 2.2 AA asks (DESIGN-SYSTEM.md §7).</summary>
[Trait("Feature", "F-CNT-17")]
public sealed partial class CmsColorTests
{
    private const double Readable = 4.5;

    [Theory]
    [InlineData(CmsTheme.Primary)]
    [InlineData(CmsTheme.PlatformBar)]
    [InlineData(CmsTheme.Success)]
    [InlineData(CmsTheme.Warning)]
    [InlineData(CmsTheme.Info)]
    [InlineData(CmsTheme.Error)]
    public void ThemeColor_OnWhite_IsReadable(string color) => Contrast(color, "#ffffff").ShouldBeGreaterThanOrEqualTo(Readable);

    [Fact]
    public void EveryStatus_HasColorsThatCanBeRead()
    {
        var css = File.ReadAllText(StyleSheet());
        foreach (var tone in Enum.GetNames<StatusTone>())
        {
            var rule = Rule(css, $".status--{tone.ToLowerInvariant()}");
            Contrast(ColorOf(rule, "color"), ColorOf(rule, "background")).ShouldBeGreaterThanOrEqualTo(Readable, tone);
        }
    }

    private static string Rule(string css, string selector)
    {
        var start = css.IndexOf(selector + " {", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, selector);
        return css[start..css.IndexOf('}', start)];
    }

    private static string ColorOf(string rule, string property)
    {
        var hex = Declaration().Matches(rule).Single(m => m.Groups["name"].Value == property).Groups["hex"].Value;
        return hex.Length == 3 ? "#" + string.Concat(hex.Select(c => $"{c}{c}")) : "#" + hex;
    }

    private static double Contrast(string one, string other)
    {
        var (a, b) = (Luminance(one), Luminance(other));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(string hex)
    {
        double Part(int start)
        {
            var value = int.Parse(hex.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Part(1)) + (0.7152 * Part(3)) + (0.0722 * Part(5));
    }

    private static string StyleSheet()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "OrakWebPlatform.sln")))
        {
            root = root.Parent;
        }

        return Path.Combine(root.FullName, "src/Orak.Web.Cms/wwwroot/css/site.css");
    }

    [GeneratedRegex(@"(?<name>[a-z-]+):\s*#(?<hex>[0-9a-f]{6}|[0-9a-f]{3});")]
    private static partial Regex Declaration();
}
