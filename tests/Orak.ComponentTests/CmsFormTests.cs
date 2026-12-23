using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Results;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.ComponentTests;

/// <summary>What every form of the panel promises: nothing typed is lost, and every mistake is shown.</summary>
[Trait("Feature", "F-CNT-17")]
public sealed class CmsFormTests : IAsyncDisposable
{
    private readonly MediaTestContext _context = new();
    private readonly FormErrors _errors;

    private int _saves;

    public CmsFormTests()
    {
        _errors = new FormErrors(_context.Services.GetRequiredService<IStringLocalizer<SharedResource>>());
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    [Fact]
    public async Task SeveralMistakes_ShowAtEachFieldAndAboveTheForm()
    {
        var form = Form();
        form.FindAll("[data-form-errors]").ShouldBeEmpty();

        _errors.Show(Wrong("Name") with
        {
            Others = [Wrong("Price")],
        });
        await form.Find("form").SubmitAsync();

        _saves.ShouldBe(1);
        form.FindAll("[data-form-errors] li button").Select(b => b.TextContent).ShouldBe(["Name of it", "Price of it"]);
        form.FindAll(".mud-input-control.mud-input-error, .mud-input-helper-text.mud-input-error").Count.ShouldBeGreaterThanOrEqualTo(2);

        // The one that is changed does not complain any more.
        await form.Find("[data-field=Name]").ChangeAsync(new ChangeEventArgs { Value = "x" });
        form.Render();
        form.FindAll("[data-form-errors] li button").Select(b => b.TextContent).ShouldBe(["Price of it"]);
    }

    [Fact]
    public void BeforeTheCircuit_TheFormCannotBeUsed()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var form = Form();

        form.Find("form").HasAttribute("inert").ShouldBeTrue();
        form.Find(".cms-form__wait").ShouldNotBeNull();
    }

    private static Error Wrong(string field) =>
        new("shop.catalog.name_required", "Shop.Catalog.NameRequired", new Dictionary<string, string> { ["field"] = field });

    private IRenderedComponent<CmsForm> Form() => _context.Render<CmsForm>(parameters => parameters
        .Add(f => f.Model, new object())
        .Add(f => f.Errors, _errors)
        .Add(f => f.OnSave, () => { _saves++; })
        .Add(f => f.ChildContent, Fields));

    private static void Fields(RenderTreeBuilder builder)
    {
        foreach (var field in new[] { "Name", "Price" })
        {
            builder.OpenComponent<FormText>(0);
            builder.AddComponentParameter(1, nameof(FormText.Field), field);
            builder.AddComponentParameter(2, nameof(FormText.Label), field + " of it");
            builder.CloseComponent();
        }
    }
}
