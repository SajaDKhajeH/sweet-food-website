using AngleSharp.Dom;
using Bunit;
using Orak.Modules.Media.Services;
using Orak.Web.Cms.Components.Shared;

namespace Orak.ComponentTests;

[Trait("Feature", "F-MED-04")]
public sealed class MediaPickerTests : IAsyncDisposable
{
    private readonly MediaTestContext _context = new();

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    private async Task<Task<IReadOnlyList<MediaItem>>> Open(int maxCount = 1, bool requireAltText = false)
    {
        Task<IReadOnlyList<MediaItem>> choice = null!;
        await _context.Dialogs.InvokeAsync(() =>
        {
            choice = MediaPicker.OpenAsync(_context.DialogService, "Pick", maxCount, requireAltText);
        });
        _context.Dialogs.WaitForElement(".media-item");
        return choice;
    }

    private IElement Image(string name) => _context.Dialogs.FindAll(".media-item").Single(i => i.TextContent.Contains(name, StringComparison.Ordinal));

    // Found and clicked in one step of the renderer: between two, the button could be drawn anew.
    private Task Click(Func<IElement> element) => _context.Dialogs.InvokeAsync(() => element().Click());

    private async Task Click(string name, bool chosen)
    {
        await Click(() => Image(name));
        _context.Dialogs.WaitForAssertion(() => Image(name).GetAttribute("aria-pressed").ShouldBe(chosen ? "true" : "false"));
    }

    private IElement Confirm => _context.Dialogs.Find(".media-picker__actions .mud-button-filled");

    private IElement Cancel => _context.Dialogs.Find(".media-picker__actions .mud-button-text");

    [Fact]
    public async Task Single_TheLastClickCounts()
    {
        _context.Media.Add("a.png");
        var b = _context.Media.Add("b.png");
        var choice = await Open();
        Confirm.HasAttribute("disabled").ShouldBeTrue();

        await Click("a.png", chosen: true);
        await Click("b.png", chosen: true);
        Image("a.png").GetAttribute("aria-pressed").ShouldBe("false");
        await Click(() => Confirm);

        (await choice).ShouldBe([b]);
    }

    [Fact]
    public async Task Multiple_KeepsTheOrderOfChoosing_AndStopsAtTheLimit()
    {
        var (a, b, c) = (_context.Media.Add("a.png"), _context.Media.Add("b.png"), _context.Media.Add("c.png"));
        var choice = await Open(maxCount: 2);

        await Click("b.png", chosen: true);
        await Click("c.png", chosen: true);
        await Click("a.png", chosen: false);
        _context.Dialogs.Find("[role=alert]").ShouldNotBeNull();
        await Click("b.png", chosen: false);
        await Click("a.png", chosen: true);
        await Click(() => Confirm);

        (await choice).ShouldBe([c, a]);
        b.ShouldNotBeNull();
    }

    [Fact]
    public async Task Cancel_ChoosesNothing()
    {
        _context.Media.Add("a.png");
        var choice = await Open();
        await Click("a.png", chosen: true);

        await Click(() => Cancel);

        (await choice).ShouldBeEmpty();
    }

    [Fact]
    public async Task ForAText_AnImageWithoutDescriptionNeedsOneFirst()
    {
        var item = _context.Media.Add("a.png");
        var choice = await Open(requireAltText: true);
        await Click("a.png", chosen: true);
        Confirm.HasAttribute("disabled").ShouldBeTrue();

        _context.Dialogs.Find("[data-field=AltText]").Input("Red linen");
        _context.Dialogs.WaitForAssertion(() => Confirm.HasAttribute("disabled").ShouldBeFalse());
        await Click(() => Confirm);

        (await choice).ShouldBe([item with { AltText = "Red linen" }]);
        _context.Media.Items.ShouldHaveSingleItem().AltText.ShouldBe("Red linen");
    }
}
