using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;
using MudBlazor.Services;
using Orak.Modules.Media.Services;
using Orak.SharedKernel.Time;
using Orak.Web.Cms.Components.Layout;

namespace Orak.ComponentTests;

/// <summary>What the media components need around them.</summary>
internal sealed class MediaTestContext : BunitContext
{
    public MediaTestContext()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices(options => options.PopoverOptions.CheckForPopoverProvider = false);
        Services.AddLocalization();
        Services.AddSingleton<IMediaLibrary>(Media);
        Services.AddSingleton<IMediaService>(Media);
        Services.AddSingleton<TimeProvider>(Clock);
        Services.AddSingleton<IDateFormatter, JalaliDateFormatter>();
        Services.AddScoped<PageProgress>();
        AddAuthorization().SetAuthorized("editor");
        Dialogs = Render<MudDialogProvider>();
    }

    public FakeMedia Media { get; } = new();

    public FakeTimeProvider Clock { get; } = new();

    /// <summary>Where open dialogs appear.</summary>
    public IRenderedComponent<MudDialogProvider> Dialogs { get; }

    public IDialogService DialogService => Services.GetRequiredService<IDialogService>();
}
