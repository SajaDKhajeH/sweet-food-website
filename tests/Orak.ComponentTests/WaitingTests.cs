using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Orak.Web.Cms.Components.Layout;
using Orak.Web.Cms.Components.Shared;

namespace Orak.ComponentTests;

/// <summary>Whoever has pressed a button sees that it works, and cannot press it twice.</summary>
[Trait("Feature", "F-CNT-19")]
public sealed class WaitingTests : IAsyncDisposable
{
    private readonly MediaTestContext _context = new();

    public WaitingTests() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    [Fact]
    public async Task ActionButton_IsBusyUntilItsWorkIsDone()
    {
        var work = new TaskCompletionSource();
        var starts = 0;
        var button = _context.Render<ActionButton>(parameters => parameters
            .Add(b => b.OnClick, () =>
            {
                starts++;
                return work.Task;
            })
            .AddChildContent("Refund"));
        IsBusy(button.Find("button")).ShouldBeFalse();

        var first = button.Find("button").ClickAsync();
        var second = button.Find("button").ClickAsync();

        starts.ShouldBe(1, "the second press was sent before the browser had heard of the first");
        IsBusy(button.Find("button")).ShouldBeTrue();
        button.Find("button").HasAttribute("disabled").ShouldBeTrue();
        button.Find("button").TextContent.ShouldContain("Refund", customMessage: "it keeps its name");

        work.SetResult();
        await Task.WhenAll(first, second);
        IsBusy(button.Find("button")).ShouldBeFalse();
        button.Find("button").HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task SaveBar_OnlyThePressedButtonIsBusy()
    {
        var bar = _context.Render<SaveBar>();

        // Something else is being saved, such as from the menu.
        bar.Render(parameters => parameters.Add(b => b.IsBusy, true).Add(b => b.IsSaving, true));
        bar.Find("button").HasAttribute("disabled").ShouldBeTrue();
        IsBusy(bar.Find("button")).ShouldBeFalse();
        bar.Render(parameters => parameters.Add(b => b.IsBusy, false).Add(b => b.IsSaving, false));

        await bar.Find("button").ClickAsync();
        IsBusy(bar.Find("button")).ShouldBeFalse("nothing is being saved yet");
        bar.Render(parameters => parameters.Add(b => b.IsBusy, true).Add(b => b.IsSaving, true));
        IsBusy(bar.Find("button")).ShouldBeTrue();

        // The next one is not its own again.
        bar.Render(parameters => parameters.Add(b => b.IsBusy, false).Add(b => b.IsSaving, false));
        bar.Render(parameters => parameters.Add(b => b.IsBusy, true).Add(b => b.IsSaving, true));
        IsBusy(bar.Find("button")).ShouldBeFalse();
    }

    [Fact]
    public async Task PageWait_CoversThePageAsLongAsSomethingIsChanged()
    {
        var progress = _context.Services.GetRequiredService<PageProgress>();
        var page = _context.Render<PageWait>();
        page.Find("[role=status]").ClassName.ShouldBe("waiting");
        page.Find("[role=status]").TextContent.Trim().ShouldBeEmpty();

        IDisposable reading = null!, saving = null!;
        await page.InvokeAsync(() => reading = progress.Start());
        page.Find("[role=status]").ClassName.ShouldBe("waiting waiting--bar");

        await page.InvokeAsync(() => saving = progress.Start(covers: true));
        page.Find("[role=status]").ClassName.ShouldBe("waiting waiting--cover");
        page.Find("[role=status]").TextContent.Trim().ShouldNotBeEmpty();

        // Twice is once.
        await page.InvokeAsync(saving.Dispose);
        await page.InvokeAsync(saving.Dispose);
        page.Find("[role=status]").ClassName.ShouldBe("waiting waiting--bar");

        await page.InvokeAsync(reading.Dispose);
        page.Find("[role=status]").ClassName.ShouldBe("waiting");
    }

    [Fact]
    public void PageWait_BeforeTheCircuit_SaysThatThePanelIsStarting()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        _context.Render<PageWait>().Find("[role=status]").ClassList.ShouldContain("waiting--starting");
    }

    private static bool IsBusy(IElement button) => button.GetAttribute("data-busy") == "true" && button.GetAttribute("aria-busy") == "true";
}
