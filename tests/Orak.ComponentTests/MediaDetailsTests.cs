using AngleSharp.Dom;
using Bunit;
using Orak.Modules.Media.Services;
using Orak.Web.Cms.Components.Shared;

namespace Orak.ComponentTests;

[Trait("Feature", "F-MED-06")]
public sealed class MediaDetailsTests : IAsyncDisposable
{
    private readonly MediaTestContext _context = new();

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    private async Task<Task<bool>> Open(MediaItem item)
    {
        Task<bool> changed = null!;
        await _context.Dialogs.InvokeAsync(() => { changed = MediaDetails.OpenAsync(_context.DialogService, item); });
        _context.Dialogs.WaitForAssertion(() => _context.Dialogs.FindAll(".mud-progress-circular").ShouldBeEmpty());
        return changed;
    }

    private IElement Delete => _context.Dialogs.Find(".mud-dialog-actions .mud-button-text-error");

    [Fact]
    public async Task Used_ListsWhereAndCannotBeDeleted()
    {
        var item = _context.Media.Add("a.png");
        var product = Guid.CreateVersion7();
        _context.Media.Uses[item.Id] =
        [
            new("ShopProduct", product, "Velvet"), new("ShopCategory", product, "Linen"), new("StorePage", product, "About"),
            new("ShopSettings", product, null), new("SiteSettings", product, null),
        ];

        await Open(item);

        var uses = _context.Dialogs.FindAll(".media-details__uses li");
        uses.Count.ShouldBe(5);
        uses[0].TextContent.ShouldContain("Velvet");
        // An editor cannot open the settings, so they are named without a link.
        uses.Select(u => u.QuerySelector("a")?.GetAttribute("href")).ShouldBe(
            [$"/shop/products/{product}", $"/shop/categories/{product}", $"/shop/pages/{product}", null, null]);
        Delete.HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public async Task Unused_IsDeletedAfterTheQuestion()
    {
        var item = _context.Media.Add("a.png");
        var changed = await Open(item);

        await _context.Dialogs.InvokeAsync(() => Delete.Click());
        _context.Dialogs.WaitForElement(".mud-message-box .mud-button-root").ShouldNotBeNull();
        _context.Media.Items.Count.ShouldBe(1);
        await _context.Dialogs.InvokeAsync(() => _context.Dialogs.Find(".mud-message-box__yes-button").Click());

        (await changed).ShouldBeTrue();
        _context.Media.Items.ShouldBeEmpty();
    }
}
