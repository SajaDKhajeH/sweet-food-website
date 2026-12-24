using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orak.Modules.Platform.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Cms.Components.Pages.Platform;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.ComponentTests;

/// <summary>The questions about the kind of a new site, and what becomes of the answers.</summary>
[Trait("Feature", "F-PLT-15")]
public sealed class TenantCreateTests : IAsyncDisposable
{
    private readonly FakeProvisioning _provisioning = new();
    private readonly MediaTestContext _context;

    public TenantCreateTests()
    {
        // The form is refused before anything else of the service is used, and the database is never opened.
        _context = new((services, context) => services
            .AddScoped<ListAddresses>()
            .AddSingleton(Options.Create(new PlatformOptions { PlatformDomain = "platform.example" }))
            .AddScoped(_ => new TenantManagement(
                new OrakDbContext(
                    new DbContextOptionsBuilder<OrakDbContext>().UseSqlServer("Server=none").Options, context.Tenants, new OrakModelOptions([])),
                _provisioning, null!, context.Tenants, new FakeGuard(), null!, null!, null!, context.Clock, NullLogger<TenantManagement>.Instance)));
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    [Fact]
    public async Task Untouched_ItIsAFabricShop()
    {
        var page = _context.Render<TenantCreate>();

        Choices(page).ShouldBe(["Cms.TenantNew.IsShopYes", "Cms.TenantNew.IsShopNo", "Cms.TenantNew.SellsFabric", "Cms.TenantNew.SellsClothing", "Cms.TenantNew.SellsOther"]);
        page.Markup.ShouldContain(Text("Cms.TenantNew.FabricShopHelp"));
        (await Send(page)).ShouldBe(Vertical.FabricShop);
    }

    // A whole domain was typed here, and later refused as an extra domain.
    [Fact]
    [Trait("Feature", "F-PLT-04")]
    public void Address_SaysWhichWordOfItIsAskedFor() =>
        _context.Render<TenantCreate>().Markup.ShouldContain("studio.platform.example");

    [Fact]
    [Trait("Feature", "F-PLT-17")]
    public async Task ShopForClothes_IsAClothingShop()
    {
        var page = _context.Render<TenantCreate>();
        await Choose(page, 3);

        page.Markup.ShouldContain(Text("Cms.TenantNew.ClothingShopHelp"));
        (await Send(page)).ShouldBe(Vertical.ClothingShop);
    }

    [Fact]
    public async Task ShopForOtherThings_IsAGeneralShop()
    {
        var page = _context.Render<TenantCreate>();
        await Choose(page, 4);

        page.Markup.ShouldContain(Text("Cms.TenantNew.GeneralShopHelp"));
        (await Send(page)).ShouldBe(Vertical.GeneralShop);
    }

    [Fact]
    public async Task NoShop_IsNotAskedWhatItSells()
    {
        var page = _context.Render<TenantCreate>();
        await Choose(page, 4);
        await Choose(page, 1);

        Choices(page).ShouldBe(["Cms.TenantNew.IsShopYes", "Cms.TenantNew.IsShopNo"]);
        (await Send(page)).ShouldBe(Vertical.Studio);

        // What it sells is still known when it is a shop after all.
        await Choose(page, 0);
        (await Send(page)).ShouldBe(Vertical.GeneralShop);
    }

    private static Task Choose(IRenderedComponent<TenantCreate> page, int index) =>
        page.FindAll("input[type=radio]")[index].ClickAsync(new MouseEventArgs());

    private async Task<Vertical?> Send(IRenderedComponent<TenantCreate> page)
    {
        _provisioning.Asked = null;
        await page.Find("form").SubmitAsync();
        return _provisioning.Asked;
    }

    private string[] Choices(IRenderedComponent<TenantCreate> page)
    {
        var names = new[] { "IsShopYes", "IsShopNo", "SellsFabric", "SellsClothing", "SellsOther" }.Select(k => $"Cms.TenantNew.{k}").ToDictionary(Text);
        return [.. page.FindAll("label.mud-radio").Select(l => names[l.TextContent.Trim()])];
    }

    private string Text(string key) => _context.Services.GetRequiredService<IStringLocalizer<SharedResource>>()[key];

    private sealed class FakeProvisioning : ITenantProvisioningService
    {
        public Vertical? Asked { get; set; }

        // Refused, so that the form stays.
        public Task<Result<ProvisionedTenant>> ProvisionAsync(
            string name, string slug, Vertical vertical, string ownerName, string ownerMobile, CancellationToken ct)
        {
            Asked = vertical;
            return Task.FromResult(Result.Failure<ProvisionedTenant>(new Error("platform.tenant.name_required", "Platform.Tenant.NameRequired")));
        }

        public Task<Result<string>> CheckSlugAsync(string? slug, CancellationToken ct) => Task.FromResult(Result.Success("x"));
    }

    private sealed class FakeGuard : IPermissionGuard
    {
        public Result Require(Permission permission) => Result.Success();

        public bool IsAllowed(Permission permission) => true;
    }
}
