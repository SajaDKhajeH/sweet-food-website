using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Services;
using Orak.Web.Cms.Components.Shared;

namespace Orak.ComponentTests;

[Trait("Feature", "F-MED-03")]
public sealed class MediaBrowserTests : IAsyncDisposable
{
    private readonly MediaTestContext _context = new();

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    private static InputFileContent File(string name) => InputFileContent.CreateFromBinary(new byte[2000], name);

    private static List<string> Names(IRenderedComponent<MediaBrowser> browser) =>
        [.. browser.FindAll(".media-item__name").Select(n => n.TextContent)];

    [Fact]
    public async Task Images_AreListed_AndAClickHandsOverTheImage()
    {
        var item = _context.Media.Add("linen.png");
        MediaItem? clicked = null;
        var browser = _context.Render<MediaBrowser>(p => p.Add(b => b.ItemClicked, i => clicked = i));

        browser.WaitForElement(".media-item");
        await browser.InvokeAsync(() => browser.Find(".media-item").Click());

        browser.WaitForAssertion(() => clicked.ShouldBe(item));
        browser.Find(".media-item").HasAttribute("aria-pressed").ShouldBeFalse();
        browser.Find(".media-item__missing").ShouldNotBeNull();
    }

    [Fact]
    public void Upload_Several_AddsTheGoodOnesAndSaysWhatIsWrongWithTheOther()
    {
        _context.Media.Refusals.Enqueue(MediaErrors.TypeNotAllowed);
        var added = new List<string>();
        var browser = _context.Render<MediaBrowser>(p => p.Add(b => b.Uploaded, i => added.Add(i.FileName)));
        browser.WaitForElement(".media-tools");

        browser.FindComponent<InputFile>().UploadFiles(File("bad.txt"), File("a.png"), File("b.png"));

        browser.WaitForAssertion(() => Names(browser).ShouldBe(["b.png", "a.png"]));
        browser.WaitForAssertion(() => browser.Find("input[type=file]").HasAttribute("disabled").ShouldBeFalse());
        added.ShouldBe(["a.png", "b.png"]);
        browser.FindAll(".media-uploads li").ShouldHaveSingleItem().TextContent.ShouldContain("bad.txt");
        browser.FindAll(".media-uploads [role=alert]").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Upload_MoreThanAllowedInAMinute_WaitsAndGoesOnByItself()
    {
        _context.Media.Refusals.Enqueue(MediaErrors.TooManyUploads);
        var browser = _context.Render<MediaBrowser>();
        browser.WaitForElement(".media-tools");

        // Returns only after the upload, which waits for the clock.
        var input = browser.FindComponent<InputFile>();
        var sending = Task.Run(() => input.UploadFiles(File("a.png")), Xunit.TestContext.Current.CancellationToken);

        browser.WaitForAssertion(() => _context.Media.Refusals.ShouldBeEmpty());
        for (var i = 0; i < 100 && _context.Media.Items.Count == 0; i++)
        {
            _context.Clock.Advance(TimeSpan.FromSeconds(5));
            await Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
        }

        browser.WaitForAssertion(() => Names(browser).ShouldBe(["a.png"]));
        await sending;
        browser.WaitForAssertion(() => browser.FindAll(".media-uploads").ShouldBeEmpty());
    }

    [Fact]
    public async Task Reload_AfterTheLastImageOfTheLastPageIsGone_ShowsThePageBefore()
    {
        for (var i = 0; i < 26; i++)
        {
            _context.Media.Add($"{i}.png");
        }

        var browser = _context.Render<MediaBrowser>();
        browser.WaitForAssertion(() => Names(browser).Count.ShouldBe(25));
        await browser.InvokeAsync(() => browser.FindAll("nav button").Single(b => b.TextContent.Trim() == "2").Click());
        browser.WaitForAssertion(() => Names(browser).ShouldBe(["0.png"]));

        _context.Media.Items.RemoveAt(25);
        await browser.InvokeAsync(browser.Instance.ReloadAsync);

        Names(browser).Count.ShouldBe(25);
    }
}
