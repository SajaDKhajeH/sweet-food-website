using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;
using MudBlazor.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Time;
using Orak.SharedKernel.Verticals;
using Orak.Web.Cms;
using Orak.Web.Cms.Components.Help;
using Orak.Web.Cms.Components.Layout;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Cms.Help;

namespace Orak.ComponentTests;

/// <summary>What the media components need around them.</summary>
internal sealed class MediaTestContext : BunitContext
{
    /// <param name="more">Services of one test; none can be added later.</param>
    public MediaTestContext(Action<IServiceCollection, MediaTestContext>? more = null)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices(options => options.PopoverOptions.CheckForPopoverProvider = false);
        Services.AddLocalization();
        Services.AddSingleton<IMediaLibrary>(Media);
        Services.AddSingleton<IMediaService>(Media);
        Services.AddSingleton<TimeProvider>(Clock);
        Services.AddSingleton<IDateFormatter, JalaliDateFormatter>();
        Services.AddScoped<PageProgress>();
        Services.AddSingleton<ITenantContext>(Tenants);
        Services.AddSingleton<IVerticalCatalog, FakeVerticals>();
        Services.AddSingleton<ISupportContactReader>(Support);
        Services.AddScoped<TenantModules>();
        Services.AddScoped<CmsRoutes>();
        Services.AddScoped<HelpLibrary>();
        Services.AddScoped<HelpSheet>();
        Services.AddScoped<SiteAddress>();
        more?.Invoke(Services, this);
        User = AddAuthorization();
        User.SetAuthorized("editor");
        Dialogs = Render<MudDialogProvider>();
    }

    public FakeMedia Media { get; } = new();

    /// <summary>Without a role at first.</summary>
    public BunitAuthorizationContext User { get; }

    /// <summary>None is set at first, and then every page exists.</summary>
    public TenantContext Tenants { get; } = new();

    /// <summary>None is entered at first.</summary>
    public FakeSupport Support { get; } = new();

    public FakeTimeProvider Clock { get; } = new();

    /// <summary>Where open dialogs appear.</summary>
    public IRenderedComponent<MudDialogProvider> Dialogs { get; }

    public IDialogService DialogService => Services.GetRequiredService<IDialogService>();

    internal sealed class FakeSupport : ISupportContactReader
    {
        public SupportContact? Contact { get; set; }

        public Task<SupportContact?> FindAsync(CancellationToken ct) => Task.FromResult(Contact);
    }

    private sealed class FakeVerticals : IVerticalCatalog
    {
        public VerticalDefinition Get(Vertical vertical) => vertical switch
        {
            Vertical.FabricShop => new(vertical, [VerticalModule.Core, VerticalModule.Shop, VerticalModule.Fabric], ["theme"], [], ["studio", "shop/size-charts", "shop/sewing"]),
            Vertical.GeneralShop => new(vertical, [VerticalModule.Core, VerticalModule.Shop], ["theme"], [], ["studio", "shop/length-guide", "shop/size-charts", "shop/sewing"]),
            Vertical.ClothingShop => new(vertical, [VerticalModule.Core, VerticalModule.Shop, VerticalModule.Clothing], ["theme"], [], ["studio", "shop/length-guide"]),
            Vertical.Studio => new(vertical, [VerticalModule.Core, VerticalModule.Studio], ["theme"], [], ["shop"]),
            _ => new(vertical, [VerticalModule.Core], ["theme"], [], ["shop", "studio"]),
        };

        public IReadOnlyList<Vertical> ListWith(VerticalModule module) =>
            [.. Enum.GetValues<Vertical>().Where(v => Get(v).HasModule(module))];
    }
}
