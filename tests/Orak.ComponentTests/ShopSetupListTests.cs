using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Security;
using Orak.Web.Cms.Components.Pages.Shop;
using Orak.Web.Cms.Help;
using Orak.Web.Common;

namespace Orak.ComponentTests;

/// <summary>The way of a new shop to its first order: one next step at a time.</summary>
[Trait("Feature", "F-CNT-21")]
public sealed class ShopSetupListTests : IAsyncDisposable
{
    private static readonly ShopSetupPage Terms = new(Guid.NewGuid(), true);
    private static readonly ShopSetupPage Returns = new(Guid.NewGuid(), false);
    private static readonly ShopSetup Done = new(true, true, true, Terms, Returns with { IsPublished = true }, true, true, true, true, true, false);

    private readonly MediaTestContext _context = new();

    public ShopSetupListTests() => _context.User.SetRoles(Roles.TenantOwner);

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    [Fact]
    public void NextStep_IsTheFirstOneThatIsOpen()
    {
        var list = Show(Done with { HasNotificationMobile = false, HasProduct = false });

        list.Find("#setup-next").TextContent.ShouldBe(Text("Cms.Setup.NotificationMobile"));
        list.Find(".setup__next a").GetAttribute("href").ShouldBe("/settings#section-notifications");
        list.FindAll(".setup__step").Count.ShouldBe(8);
        list.FindAll(".setup__step--done").Count.ShouldBe(6);
        list.Find("[aria-current=step]").TextContent.ShouldContain(Text("Cms.Setup.NotificationMobile"));
    }

    [Fact]
    public void Texts_AreOneStep_ThatLeadsToThePageThatIsLeft()
    {
        var list = Show(Done with { Returns = Returns });

        list.Find("#setup-next").TextContent.ShouldBe(Text("Cms.Setup.Texts"));
        list.Find(".setup__next a").GetAttribute("href").ShouldBe($"/shop/pages/{Returns.Id}");
    }

    [Fact]
    public async Task How_OpensTheHelpForTheStep()
    {
        var list = Show(Done with { HasShipping = false });

        var click = list.Find(".setup__next button").ClickAsync(new MouseEventArgs());

        _context.Dialogs.WaitForElement("#help-title").TextContent.ShouldBe(HelpCatalog.Topics["shipping-price"].Title);
        await _context.Dialogs.FindAll(".help-sheet__bar button")[^1].ClickAsync(new MouseEventArgs());
        await click;
    }

    [Fact]
    public void Complete_SuggestsATrialPurchase_UntilTheFirstOrder()
    {
        Show(Done).Markup.ShouldContain(Text("Cms.Setup.Trial"));

        Show(Done with { HasOrders = true }).Markup.ShouldBeEmpty();
    }

    private IRenderedComponent<ShopSetupList> Show(ShopSetup setup) => _context.Render<ShopSetupList>(p => p.Add(l => l.Setup, setup));

    private string Text(string key) => _context.Services.GetRequiredService<IStringLocalizer<SharedResource>>()[key];
}
