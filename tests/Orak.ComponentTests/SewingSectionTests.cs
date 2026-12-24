using Bunit;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Web.Cms.Components.Pages.Shop;

namespace Orak.ComponentTests;

/// <summary>The garments of an order that are sewn to measure, on its page in the panel.</summary>
[Trait("Feature", "F-SHP-60")]
public sealed class SewingSectionTests : IAsyncDisposable
{
    private readonly MediaTestContext _context = new();

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    [Fact]
    public void Garment_WithoutAStage_CanOnlyBeMovedOn()
    {
        var section = Show(Garment(isOpen: true));

        Buttons(section).ShouldBe(["ثبت مرحله بعد"]);
        section.FindAll(".sewing__steps li").ShouldBeEmpty();
    }

    [Fact]
    public void OnlyTheLastStage_CanBeTakenBack()
    {
        var section = Show(Garment(isOpen: true, SewingStage.Sewing, SewingStage.Cutting));

        var steps = section.FindAll(".sewing__steps > li");
        steps.Count.ShouldBe(2);
        steps[0].QuerySelectorAll("button").Length.ShouldBe(2, "edit and take back");
        steps[1].QuerySelectorAll("button").Length.ShouldBe(1, "edit");
        section.FindAll(".sewing__photos a").Select(a => a.GetAttribute("rel")).ShouldAllBe(rel => rel == "noopener");
    }

    [Fact]
    public void FinishedOrShippedGarment_CannotBeMovedOn()
    {
        Buttons(Show(Garment(isOpen: true, SewingStage.Ready))).ShouldNotContain("ثبت مرحله بعد");

        // What the buyer was told may still be corrected.
        Buttons(Show(Garment(isOpen: false, SewingStage.Fitting))).ShouldBe(["ویرایش عکس و یادداشت"]);
    }

    private IRenderedComponent<SewingSection> Show(SewingGarment garment) =>
        _context.Render<SewingSection>(p => p.Add(s => s.Garments, [garment]).Add(s => s.BuyerLink, "https://shop.test/order/x"));

    private static List<string> Buttons(IRenderedComponent<SewingSection> section) =>
        [.. section.FindAll("button").Select(b => b.TextContent.Trim())];

    private static SewingGarment Garment(bool isOpen, params SewingStage[] latestFirst) => new(
        Guid.CreateVersion7(), "Dress", null, isOpen,
        [.. latestFirst.Select(s => new SewingGarmentStep(Guid.CreateVersion7(), s, DateTimeOffset.UnixEpoch, "Sara", "Note", [Guid.CreateVersion7()], []))]);
}
