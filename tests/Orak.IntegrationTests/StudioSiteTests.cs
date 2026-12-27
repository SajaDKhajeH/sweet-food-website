using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Services;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Studio.Automation;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

/// <summary>A studio from its panel to its visitors (STUDIO.md).</summary>
public sealed partial class StudioSiteTests(StudioSiteTests.Site site) : IClassFixture<StudioSiteTests.Site>, IAsyncLifetime
{
    private const string Mobile = "09121234567";
    private const string StudioMobile = "09121110000";
    private const string OwnerMobile = "09120000001";

    private static int _tenants;

    private string _address = null!;
    private Guid _tenant;

    private HttpClient Client => site.Client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        (site.User.Role, site.User.UserId) = (Roles.TenantOwner, Site.Owner.Id);
        (_address, _tenant) = await AddTenant(Vertical.Studio);
        await InTenant(s => s.GetRequiredService<SiteSettingsService>()
            .SaveAsync(new SiteSettingsInput { BusinessName = "Test studio", Mobile = StudioMobile, NotificationMobile = OwnerMobile }, Ct));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    [Trait("Feature", "F-STU-02")]
    public async Task Pages_ShowWhatTheStaffEntered()
    {
        var wedding = await AddOffering("Wedding");
        await AddOffering("Unlisted", PublishStatus.Draft);
        var film = await AddFilm("Showreel", isPublic: true);
        var image = await AddImage();
        await AddWork("Garden", wedding, image, film);
        await AddWork("Unfinished", wedding, image, status: PublishStatus.Draft);
        await InTenant(s => s.GetRequiredService<TestimonialService>().SaveAsync(null, new TestimonialInput { Author = "Mina", Body = "Lovely" }, Ct));
        await InTenant(s => s.GetRequiredService<CommonQuestionService>().SaveAsync(null, new CommonQuestionInput { Question = "When?", Answer = "Soon" }, Ct));
        await InTenant(s => s.GetRequiredService<TeamService>().SaveAsync(null, new TeamMemberInput { Name = "Ali", Role = "Editor" }, Ct));
        await SaveSettings(s =>
        {
            (s.HeroTitle, s.AboutHtml, s.ShowreelFilmId, s.BookingAddress) = ("Your day", "<p>Since 1390</p><script>x</script>", film, "https://book.example.ir/");
            (s.Figures[0].Number, s.Figures[0].Label) = ("12", "years");
        });

        var home = await Html("/");
        foreach (var part in new[] { "Your day", "Wedding", "Garden", "Mina", "When?", "years", "https://book.example.ir/", $"/film/{film:N}", "ProfessionalService", "FAQPage" })
        {
            home.ShouldContain(part);
        }

        (await Html("/services")).ShouldContain("href=\"/services/wedding\"");
        (await Html("/services/wedding")).ShouldContain("Garden");
        (await Html("/portfolio?service=wedding")).ShouldContain("Garden");
        (await Html("/portfolio/garden")).ShouldContain($"/media/{image:N}/");
        (await Html("/about")).ShouldContain("<p>Since 1390</p>");
        (await Html("/about")).ShouldContain("Ali");
        (await Html("/contact")).ShouldContain($"tel:{StudioMobile}");
        (await Html("/sitemap.xml")).ShouldContain("/portfolio/garden");

        foreach (var path in new[] { "/", "/services", "/services/wedding", "/portfolio", "/portfolio/garden", "/about", "/contact", "/request" })
        {
            var html = await Html(path);
            html.ShouldNotContain("Unlisted", customMessage: path);
            html.ShouldNotContain("Unfinished", customMessage: path);
            html.ShouldNotContain("<script>x", customMessage: path);
            html.ShouldNotContain(" style=", customMessage: path);
            Regex.Count(html, "<h1").ShouldBe(1, path);
        }

        foreach (var path in new[] { "/services/unlisted", "/portfolio/unfinished", "/portfolio?service=none", "/portfolio?page=9", "/shop", "/cart", "/account" })
        {
            (await new Visitor(this).Get(path)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
        }
    }

    [Fact]
    public async Task Portfolio_WithManyWorks_HasPages()
    {
        var wedding = await AddOffering("Wedding");
        var image = await AddImage();
        for (var i = 0; i <= StudioSiteReader.PageSize; i++)
        {
            await AddWork($"Number {i:00}", wedding, image);
        }

        var first = Titles(await Html("/portfolio"));
        var second = Titles(await Html("/portfolio?page=2"));

        first.Count.ShouldBe(StudioSiteReader.PageSize);
        second.ShouldHaveSingleItem();
        first.ShouldNotContain(second.Single());
        (await new Visitor(this).Get("/portfolio?page=3")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await new Visitor(this).Get("/portfolio?page=x")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        static HashSet<string> Titles(string html) => [.. Regex.Matches(html, "/portfolio/number-[0-9]{2}").Select(m => m.Value)];
    }

    [Fact]
    [Trait("Feature", "F-STU-02")]
    public async Task Pages_OfAnEmptyStudio_Work()
    {
        foreach (var path in new[] { "/", "/services", "/portfolio", "/about", "/contact", "/request" })
        {
            (await new Visitor(this).Get(path)).StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound);
        }

        (await Html("/")).ShouldContain("Test studio");
        (await Html("/request")).ShouldContain("Input.Mobile");
    }

    [Fact]
    [Trait("Feature", "F-STU-02")]
    public async Task Pages_OfAStudio_AreNotThoseOfAShop()
    {
        (_address, _tenant) = await AddTenant(Vertical.FabricShop);

        foreach (var path in new[] { "/services", "/portfolio", "/request", "/about", "/contact", $"/v/{new string('a', 32)}", $"/film/{Guid.CreateVersion7():N}" })
        {
            (await new Visitor(this).Get(path)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
        }
    }

    [Fact]
    [Trait("Feature", "F-STU-04")]
    public async Task Request_OfAVisitor_ReachesTheStaffOnce()
    {
        var wedding = await AddOffering("Wedding");
        var visitor = new Visitor(this);
        var token = TokenOf(await visitor.Html("/request?service=wedding"));
        (string, string)[] form =
        [
            ("token", token), ("Input.Kind", "Samples"), ("Input.FullName", "Sara"), ("Input.Mobile", "۰۹۱۲ ۱۲۳ ۴۵۶۷"),
            ("Input.OfferingId", $"{wedding}"), ("Input.EventText", "June"), ("Input.Message", "<b>calm</b>"),
        ];

        var sent = await visitor.Post("/request", form);
        sent.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var code = Regex.Match(sent.Headers.Location!.OriginalString, "^/request/sent\\?code=(ST-[0-9]{6}-[A-Z0-9]{4})$").Groups[1].Value;
        code.ShouldNotBeEmpty();
        (await visitor.Html($"/request/sent?code={code}")).ShouldContain(code);
        (await visitor.Post("/request", form)).Headers.Location!.OriginalString.ShouldEndWith(code);

        var item = (await List()).ShouldHaveSingleItem();
        var file = await File(item.Id);
        (file.FullName, file.Mobile, file.OfferingTitle, file.Message).ShouldBe(("Sara", Mobile, "Wedding", "<b>calm</b>"));
        (file.Status, file.Source, file.AssignedTo).ShouldBe((StudioRequestStatus.New, StudioRequestSource.Site, null));
        await Change(async db =>
        {
            var messages = await db.Set<OutboxMessage>().ToListAsync(Ct);
            messages.Select(m => m.To).ShouldBe([OwnerMobile, Mobile], ignoreOrder: true);

            // The message to the studio says nothing about the customer.
            messages.Single(m => m.To == OwnerMobile).Body.ShouldNotContain("Sara");
        });
    }

    [Fact]
    [Trait("Feature", "F-STU-04")]
    public async Task Request_WrongForgedOrTooMany_IsNotStored()
    {
        var visitor = new Visitor(this);
        var token = TokenOf(await visitor.Html("/request"));

        var empty = await (await visitor.Post("/request", ("token", token), ("Input.Kind", "Samples"), ("Input.Mobile", "123"))).Content.ReadAsStringAsync(Ct);
        Regex.Count(empty, "aria-invalid=\"true\"").ShouldBe(2);
        (await visitor.Post("/request", ("token", "x"), ("Input.FullName", "Sara"), ("Input.Mobile", Mobile))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await visitor.Post("/request", "https://example.org", ("token", token), ("Input.FullName", "Sara"), ("Input.Mobile", Mobile)))
            .IsSuccessStatusCode.ShouldBeFalse();

        // A program fills in every field; it is thanked like a person.
        (await visitor.Post("/request", ("token", token), ("Input.FullName", "Sara"), ("Input.Mobile", Mobile), ("website", "x"))).ShouldBeRedirectTo("/request/sent");
        (await List()).ShouldBeEmpty();

        for (var i = 1; i <= 4; i++)
        {
            token = TokenOf(await visitor.Html("/request"));
            var answer = await visitor.Post("/request", ("token", token), ("Input.Kind", "Contact"), ("Input.FullName", "Sara"), ("Input.Mobile", Mobile));
            answer.StatusCode.ShouldBe(i <= 3 ? HttpStatusCode.Redirect : HttpStatusCode.OK);
        }

        (await List()).Count.ShouldBe(3);
    }

    // Each was counted before any other was written, so that all of them were taken and answered by an SMS.
    [Fact]
    [Trait("Feature", "F-STU-04")]
    public async Task Request_ManyAtTheSameMoment_KeepsTheLimit()
    {
        var visitor = new Visitor(this);
        var tokens = new List<string>();
        for (var i = 0; i < 8; i++)
        {
            tokens.Add(TokenOf(await visitor.Html("/request")));
        }

        var answers = await Task.WhenAll(tokens.Select(token => new Visitor(this).Post(
            "/request", ("token", token), ("Input.Kind", "Contact"), ("Input.FullName", "Sara"), ("Input.Mobile", Mobile))));

        answers.Count(a => a.StatusCode == HttpStatusCode.Redirect).ShouldBe(3);
        (await List()).Count.ShouldBe(3);
        await Change(async db => (await db.Set<OutboxMessage>().CountAsync(m => m.To == Mobile, Ct)).ShouldBe(3));
    }

    [Fact]
    [Trait("Feature", "F-STU-04")]
    public async Task Request_Deleted_TakesItsMessagesWithIt()
    {
        var (id, other) = (await AddRequest(), await AddRequest("09129999999"));
        var film = await AddFilm("Garden");
        await AddLink(id, film);
        await AddLink(other, film);

        (await InScope(s => s.GetRequiredService<StudioRequestService>().DeleteAsync(id, Ct))).Error.ShouldBeNull();

        await Change(async db => (await db.Set<OutboxMessage>().SingleAsync(Ct)).RelatedEntityId.ShouldBe(other));
    }

    [Fact]
    [Trait("Feature", "F-STU-04")]
    public async Task Request_IsGivenToSomebodyFollowedUpAndEnded()
    {
        var id = await AddRequest();
        (await File(id)).AssignedTo.ShouldBe(Site.Owner.Id);

        await Act(id, (s, v) => s.AssignAsync(id, Site.Editor.Id, v, Ct));
        await Change(async db => (await db.Set<OutboxMessage>().SingleAsync(Ct)).To.ShouldBe(Site.Editor.Mobile));
        (await TryAct(id, (s, v) => s.AssignAsync(id, Guid.CreateVersion7(), v, Ct))).Error!.Code.ShouldBe("studio.request.person_not_found");

        // The editor sees it among their own and may end it, but not open it again.
        (site.User.Role, site.User.UserId) = (Roles.TenantEditor, Site.Editor.Id);
        (await List(StudioRequestQueue.Mine)).ShouldHaveSingleItem().Id.ShouldBe(id);
        await Act(id, (s, v) => s.FollowUpAsync(id, JalaliDate.Format(TehranTime.DayOf(site.Clock.GetUtcNow())), v, Ct));
        (await List(StudioRequestQueue.Due)).ShouldHaveSingleItem();
        await Act(id, (s, v) => s.MoveAsync(id, StudioRequestStatus.Won, "Signed", v, Ct));
        (await List(StudioRequestQueue.Due)).ShouldBeEmpty();
        (await File(id)).NextStatuses.ShouldBeEmpty();
        (await TryAct(id, (s, v) => s.MoveAsync(id, StudioRequestStatus.InProgress, null, v, Ct))).Error!.Code.ShouldBe("identity.access.denied");
        (await InScope(s => s.GetRequiredService<StudioRequestService>().DeleteAsync(id, Ct))).IsSuccess.ShouldBeFalse();
        (await InScope(async s => (Result)await s.GetRequiredService<StudioSettingsService>().GetAsync(Ct))).IsSuccess.ShouldBeFalse();

        (site.User.Role, site.User.UserId) = (Roles.TenantOwner, Site.Owner.Id);
        await Act(id, (s, v) => s.MoveAsync(id, StudioRequestStatus.InProgress, null, v, Ct));
        var file = await File(id);
        file.History.ShouldContain(h => h.Kind == StudioRequestEventKind.Note && h.Note == "Signed");

        // What was seen before somebody else's change is not written over it.
        (await InScope(s => s.GetRequiredService<StudioRequestService>().MoveAsync(id, StudioRequestStatus.Lost, null, new byte[8], Ct)))
            .Error!.Code.ShouldBe("studio.conflict");
        (await InScope(s => s.GetRequiredService<StudioRequestService>().DeleteAsync(id, Ct))).IsSuccess.ShouldBeTrue();
        (await List()).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Feature", "F-STU-03")]
    public async Task Film_Public_IsPlayedInPieces_AndPrivateIsNotThere()
    {
        var shown = await AddFilm("Showreel", isPublic: true);
        var hidden = await AddFilm("Wedding");
        var visitor = new Visitor(this);

        var piece = await visitor.Get($"/film/{shown:N}", range: (4, 7));
        piece.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        piece.Content.Headers.ContentType!.MediaType.ShouldBe("video/mp4");
        (await piece.Content.ReadAsStringAsync(Ct)).ShouldBe("ftyp");
        (await visitor.Get($"/film/{hidden:N}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // A page that shows it keeps it public.
        await AddWork("Garden", null, await AddImage(), shown);
        (await TrySaveFilm(shown, f => f.IsPublic = false)).Error!.Code.ShouldBe("studio.film.on_site");
        (await InScope(async s => (Result)await s.GetRequiredService<PortfolioService>().SaveAsync(
            null, new PortfolioItemInput { Title = "Other", ImageIds = [await AddImage()], FilmId = hidden }, Ct))).Error!.Code.ShouldBe("studio.film.not_public");
    }

    [Fact]
    [Trait("Feature", "F-STU-03")]
    public async Task Film_OnlyPlayableFilesAreKept_AndUnusedOnesGoAfterADay()
    {
        await Refused("studio.film.not_mp4", "<html>"u8.ToArray());
        await Refused("studio.film.codec", TestFilms.Mp4(format: "hvc1"));
        await Refused("studio.film.too_large", TestFilms.Mp4(padding: 1024 * 1024));

        var film = await AddFilm("Wedding");
        await Upload();
        Files().Length.ShouldBe(2);
        WrittenBefore(TimeSpan.Zero);
        await site.App.Services.GetRequiredService<FilmCleanup>().RunAsync(Ct);
        Files().Length.ShouldBe(2);

        WrittenBefore(TimeSpan.FromDays(2));
        await site.App.Services.GetRequiredService<FilmCleanup>().RunAsync(Ct);
        Files().ShouldHaveSingleItem();
        await Change(async db => Path.GetFileNameWithoutExtension(Files().Single())
            .ShouldBe((await db.Set<Film>().SingleAsync(f => f.Id == film, Ct)).FileId!.Value.ToString("N")));

        async Task Refused(string code, byte[] file) =>
            (await InScope(async s => (Result)await s.GetRequiredService<FilmService>().UploadAsync(new MemoryStream(file), Ct))).Error!.Code.ShouldBe(code);

        string[] Files() => Directory.GetFiles(FilmFolder);

        // The disk has the real time; the clock of the app is ahead of it when a test that moved it ran before.
        void WrittenBefore(TimeSpan age)
        {
            foreach (var file in Files())
            {
                System.IO.File.SetLastWriteTimeUtc(file, site.Clock.GetUtcNow().UtcDateTime - age);
            }
        }
    }

    // Each saw the space that was left before the other had filled it.
    [Fact]
    [Trait("Feature", "F-STU-03")]
    public async Task Film_TwoAtTheSameMoment_ShareTheSpaceThatIsLeft()
    {
        await Upload();
        var film = TestFilms.Mp4();
        await using (var large = System.IO.File.Create(Path.Combine(FilmFolder, "large.mp4")))
        {
            large.SetLength((1024L * 1024 * 1024) - (film.Length * 5 / 2));
        }

        await WithOptions(o => o.MaxFilmStorageGigabytes = 1, async () =>
        {
            var (first, second) = (new HeldStream(film), new HeldStream(film));
            var uploads = Task.WhenAll(Send(first), Send(second));
            await Task.WhenAll(first.Asked, second.Asked).WaitAsync(TimeSpan.FromSeconds(30), Ct);
            first.LetGo();
            second.LetGo();

            var results = await uploads;
            results.Count(r => r.IsSuccess).ShouldBe(1);
            results.Single(r => !r.IsSuccess).Error!.Code.ShouldBe("studio.film.space_full");
            Directory.GetFiles(FilmFolder).Length.ShouldBe(3);
        });

        Task<Result> Send(Stream content) =>
            InScope(async s => (Result)await s.GetRequiredService<FilmService>().UploadAsync(content, Ct));
    }

    [Fact]
    [Trait("Feature", "F-STU-03")]
    public async Task Film_WhenTheDiskIsNearlyFull_IsRefused()
    {
        await WithOptions(o => o.MinFreeDiskGigabytes = 100_000, async () =>
        {
            (await InScope(async s => (Result)await s.GetRequiredService<FilmService>().UploadAsync(new MemoryStream(TestFilms.Mp4()), Ct)))
                .Error!.Code.ShouldBe("studio.film.space_full");
            Directory.GetFiles(FilmFolder).ShouldBeEmpty();
        });
        await Upload();
    }

    [Fact]
    [Trait("Feature", "F-STU-05")]
    public async Task Link_WithTheCode_ShowsItsFilmsWithTheNumberOfTheCustomer()
    {
        var (first, second, other) = (await AddFilm("Garden"), await AddFilm("Evening"), await AddFilm("Other"));
        var id = await AddRequest();
        var link = await AddLink(id, second, first);
        (await File(id)).Status.ShouldBe(StudioRequestStatus.SamplesSent);
        await Change(async db => (await db.Set<OutboxMessage>().SingleAsync(Ct)).Body.ShouldContain(link));

        // The address alone tells nothing.
        var visitor = new Visitor(this);
        var door = await visitor.Get(link);
        door.Headers.CacheControl!.NoStore.ShouldBeTrue();
        door.Headers.GetValues("Referrer-Policy").ShouldBe(["strict-origin"]);
        var html = await door.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("content=\"noindex");
        foreach (var secret in new[] { "Sara", Mobile, FaDigits.ToPersian(Mobile), "Garden", "Evening", $"{first:N}" })
        {
            html.ShouldNotContain(secret);
        }

        (await visitor.Get($"{link}/{first:N}")).ShouldBeRedirectTo(link);
        (await visitor.Get($"{link}/film/{first:N}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await Enter(visitor, link);
        var room = await visitor.Html(link);
        room.IndexOf("Evening", StringComparison.Ordinal).ShouldBeLessThan(room.IndexOf("Garden", StringComparison.Ordinal));
        room.ShouldNotContain("Other");
        var watch = await visitor.Html($"{link}/{first:N}");
        Regex.Count(watch[watch.IndexOf("data-marks", StringComparison.Ordinal)..], $"<bdi dir=\"ltr\">{FaDigits.ToPersian(Mobile)}</bdi>").ShouldBeGreaterThanOrEqualTo(3);
        watch.ShouldContain("nodownload");
        watch.ShouldNotContain(" download");

        var piece = await visitor.Get($"{link}/film/{first:N}", range: (4, 7), purpose: "video");
        piece.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        piece.Headers.CacheControl!.NoStore.ShouldBeTrue();

        // Neither as a page of its own, nor by a script, nor one that was not chosen, nor in another browser.
        foreach (var purpose in new[] { "document", "empty", "iframe" })
        {
            (await visitor.Get($"{link}/film/{first:N}", purpose: purpose)).StatusCode.ShouldBe(HttpStatusCode.NotFound, purpose);
        }

        (await visitor.Get($"{link}/film/{other:N}", purpose: "video")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await visitor.Get($"{link}/{other:N}")).StatusCode.ShouldNotBe(HttpStatusCode.OK);
        (await new Visitor(this).Get($"{link}/film/{first:N}", purpose: "video")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var seen = (await File(id)).Links.ShouldHaveSingleItem();
        seen.OpenCount.ShouldBe(1);
        seen.Films.Select(f => f.ViewCount).ShouldBe([0, 1]);
        (await File(id)).History.Count(h => h.Kind == StudioRequestEventKind.LinkOpened).ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-STU-05")]
    public async Task Link_StopsAtItsEndOrWhenItIsTakenBack_AndCanBeExtended()
    {
        var film = await AddFilm("Garden");
        var id = await AddRequest();
        var link = await AddLink(id, film);
        var visitor = new Visitor(this);
        await Enter(visitor, link);

        site.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));
        var over = await visitor.Get(link);
        over.StatusCode.ShouldBe(HttpStatusCode.Gone);
        (await over.Content.ReadAsStringAsync(Ct)).ShouldContain("href=\"/request\"");
        (await visitor.Get($"{link}/film/{film:N}", purpose: "video")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await visitor.Post(link + "?handler=Send")).StatusCode.ShouldBe(HttpStatusCode.Gone);

        // The same browser goes on without a new code.
        var linkId = (await File(id)).Links.Single().Id;
        await ActOnLink(id, (s, v) => s.ExtendAsync(id, linkId, "۳", v, Ct));
        (await visitor.Get($"{link}/film/{film:N}", purpose: "video")).StatusCode.ShouldBe(HttpStatusCode.OK);

        await ActOnLink(id, (s, v) => s.RevokeAsync(id, linkId, v, Ct));
        (await visitor.Get(link)).StatusCode.ShouldBe(HttpStatusCode.Gone);
        (await visitor.Get($"{link}/film/{film:N}", purpose: "video")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var file = await File(id);
        (await InScope(s => s.GetRequiredService<ViewingLinkService>().ExtendAsync(id, linkId, "3", file.Version, Ct))).Error!.Code.ShouldBe("studio.link.over");
    }

    [Fact]
    [Trait("Feature", "F-STU-05")]
    public async Task Link_OfAnotherCustomerOrStudio_IsNotOpenedByTheSameTicket()
    {
        var film = await AddFilm("Garden");
        var mine = await AddLink(await AddRequest(), film);
        var other = await AddLink(await AddRequest("09129999999"), film);
        var visitor = new Visitor(this);
        await Enter(visitor, mine);

        (await visitor.Html(other)).ShouldNotContain("Garden");
        (await visitor.Get($"{other}/film/{film:N}", purpose: "video")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // The same address in another studio was never made.
        var home = _tenant;
        (_address, _tenant) = await AddTenant(Vertical.Studio);
        (await visitor.Get(mine)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await visitor.Get($"{mine}/film/{film:N}", purpose: "video")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await InScope(async s => (Result)await s.GetRequiredService<FilmService>().GetAsync(film, Ct))).Error!.Code.ShouldBe("studio.not_found");
        _tenant.ShouldNotBe(home);
    }

    [Fact]
    [Trait("Feature", "F-STU-05")]
    public async Task Link_WrongCodes_CloseTheDoor()
    {
        var link = await AddLink(await AddRequest(), await AddFilm("Garden"));
        var visitor = new Visitor(this);
        (await visitor.Post(link + "?handler=Send")).ShouldBeRedirectTo(link);
        var code = ShownCode(await visitor.Html(link));
        for (var i = 0; i < 5; i++)
        {
            (await visitor.Post(link, ("code", code == "111111" ? "222222" : "111111"))).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await visitor.Post(link, ("code", code))).StatusCode.ShouldBe(HttpStatusCode.OK);
        visitor.Cookies.ShouldBeEmpty();
        (await visitor.Post(link, "https://example.org", ("code", code))).IsSuccessStatusCode.ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-STU-05")]
    public async Task Link_WhenTheNumberIsCorrected_IsTakenBack()
    {
        var film = await AddFilm("Garden");
        var id = await AddRequest();
        var link = await AddLink(id, film);

        await Act(id, (s, v) => s.CorrectAsync(id, "Sara", "09129999999", v, Ct));

        (await new Visitor(this).Get(link)).StatusCode.ShouldBe(HttpStatusCode.Gone);
        (await File(id)).Mobile.ShouldBe("09129999999");

        // The message with the link was still waiting, and would have gone to the wrong number.
        await Change(async db => (await db.Set<OutboxMessage>().CountAsync(Ct)).ShouldBe(0));
    }

    // It was passed over because it no longer worked, and worked again for the wrong number once it was extended.
    [Fact]
    [Trait("Feature", "F-STU-05")]
    public async Task Link_ThatHadExpiredWhenTheNumberWasCorrected_CannotBeExtended()
    {
        var id = await AddRequest();
        await AddLink(id, await AddFilm("Garden"));
        var link = (await File(id)).Links.Single().Id;
        site.Clock.Advance(TimeSpan.FromDays(8));

        await Act(id, (s, v) => s.CorrectAsync(id, "Sara", "09129999999", v, Ct));

        var version = (await File(id)).Version;
        (await InScope(s => s.GetRequiredService<ViewingLinkService>().ExtendAsync(id, link, "3", version, Ct))).Error!.Code.ShouldBe("studio.link.over");
    }

    // A second click, or a colleague at the same moment: one link and one SMS.
    [Fact]
    [Trait("Feature", "F-STU-05")]
    public async Task Link_MadeTwiceFromTheSamePage_IsMadeOnce()
    {
        var id = await AddRequest();
        var film = await AddFilm("Garden");
        await AddLink(id, film);
        var version = (await File(id)).Version;

        (await Create()).Error.ShouldBeNull();
        (await Create()).Error!.Code.ShouldBe("studio.conflict");
        (await File(id)).Links.Count.ShouldBe(2);

        Task<Result> Create() => InScope(s =>
            s.GetRequiredService<ViewingLinkService>().CreateAsync(id, new ViewingLinkInput { FilmIds = [film], Days = "7" }, version, Ct));
    }

    [Fact]
    [Trait("Feature", "F-STU-07")]
    public async Task Link_WithThePlayerOfAService_GivesItTheNumberAndAllowsItsFrame()
    {
        var film = (await InTenant(s => s.GetRequiredService<FilmService>().SaveAsync(
            null, new FilmInput { Title = "Garden", Source = FilmSource.Embed, EmbedAddress = "https://player.negavid.com/v/1?text={mobile}" }, Ct)));
        var link = await AddLink(await AddRequest(), film);
        var visitor = new Visitor(this);
        await Enter(visitor, link);

        var page = await visitor.Get($"{link}/{film:N}");
        (await page.Content.ReadAsStringAsync(Ct)).ShouldContain($"src=\"https://player.negavid.com/v/1?text={Mobile}\"");
        page.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("frame-src https://negavid.com https://*.negavid.com");
        (await visitor.Get("/")).Headers.GetValues("Content-Security-Policy").Single().ShouldNotContain("negavid");
    }

    [Fact]
    [Trait("Feature", "F-STU-06")]
    public async Task Automation_GetsEachRequest_AndTriesAgainWhenItIsAway()
    {
        await SaveSettings(s => (s.SendsToAutomation, s.AutomationKey) = (true, "studio-key"));
        await Change(async db => (await db.Set<StudioSettings>().SingleAsync(Ct)).AutomationKeyProtected!.ShouldNotContain("studio-key"));
        (await InTenant(s => s.GetRequiredService<StudioSettingsService>().GetAsync(Ct))).AutomationKey.ShouldBeNull();
        var id = await AddRequest();
        var dispatcher = site.App.Services.GetRequiredService<AutomationDispatcher>();

        site.Automation.Answer = new AutomationAnswer(false);
        await dispatcher.RunAsync(Ct);
        await dispatcher.RunAsync(Ct);
        site.Automation.Taken(id).ShouldBe(["studio-key"]);
        (await File(id)).Automation.ShouldBe(AutomationState.Pending);

        site.Automation.Answer = new AutomationAnswer(true, "4711");
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        await dispatcher.RunAsync(Ct);
        await dispatcher.RunAsync(Ct);
        site.Automation.Taken(id).Count.ShouldBe(2);
        var file = await File(id);
        (file.Automation, file.AutomationReference).ShouldBe((AutomationState.Sent, "4711"));
    }

    [Fact]
    [Trait("Feature", "F-STU-08")]
    public async Task Booking_FollowsTheAutomationSystem_AndOutlivesIt()
    {
        const string Typed = "https://typed.example.ir/";
        var refresh = site.App.Services.GetRequiredService<BookingAddressRefresh>();
        await AddOffering("Wedding");
        BookingLinks(await Html("/")).ShouldBeEmpty();
        await SaveSettings(s => s.BookingAddress = Typed);
        BookingLinks(await Html("/")).Distinct().ShouldBe([Typed]);

        // A key that the system does not know yet changes nothing.
        await SaveSettings(s => s.AutomationKey = "booking-key");
        BookingLinks(await Html("/")).Distinct().ShouldBe([Typed]);

        // The owner sees the answer to a new key at once, and can go on saving.
        site.Automation.Booking["other-key"] = new BookingAnswer(true, "https://book.example.ir");
        var saved = await SaveSettings(s => s.AutomationKey = "other-key");
        (saved.IsBookingFromSystem, saved.SystemBookingAddress, saved.SendsToAutomation).ShouldBe((true, "https://book.example.ir", false));
        (await InTenant(s => s.GetRequiredService<StudioSettingsService>().SaveAsync(saved, Ct))).BookingAddress.ShouldBe(Typed);
        var home = BookingLinks(await Html("/"));
        home.Count.ShouldBe(5); // header, menu of a phone, opening, closing call, footer
        home.ShouldAllBe(a => a == "https://book.example.ir");
        BookingLinks(await Html("/services")).Count.ShouldBe(4);

        // Away: the last address stays.
        site.Automation.Booking["other-key"] = new BookingAnswer(false);
        await refresh.RunAsync(Ct);
        BookingLinks(await Html("/")).Distinct().ShouldBe(["https://book.example.ir"]);

        // Moved, then closed: the address typed by hand does not come back.
        site.Automation.Booking["other-key"] = new BookingAnswer(true, "https://new.example.ir");
        await refresh.RunAsync(Ct);
        BookingLinks(await Html("/")).Distinct().ShouldBe(["https://new.example.ir"]);
        site.Automation.Booking["other-key"] = new BookingAnswer(true);
        await refresh.RunAsync(Ct);
        BookingLinks(await Html("/")).ShouldBeEmpty();

        // Without the connection the owner types it again.
        await SaveSettings(s => s.RemoveAutomationKey = true);
        await refresh.RunAsync(Ct);
        BookingLinks(await Html("/")).Distinct().ShouldBe([Typed]);
    }

    [Fact]
    [Trait("Feature", "F-STU-08")]
    public async Task Booking_AnswerOfAnotherStudio_ReachesOnlyThatStudio()
    {
        await AddOffering("Wedding");
        site.Automation.Booking["key-one"] = new BookingAnswer(true, "https://one.example.ir");
        await SaveSettings(s => s.AutomationKey = "key-one");
        var (address, tenant) = (_address, _tenant);
        (_address, _tenant) = await AddTenant(Vertical.Studio);
        await AddOffering("Portrait");
        site.Automation.Booking["key-two"] = new BookingAnswer(true, "https://two.example.ir");
        await SaveSettings(s => s.AutomationKey = "key-two");

        await site.App.Services.GetRequiredService<BookingAddressRefresh>().RunAsync(Ct);

        BookingLinks(await Html("/")).Distinct().ShouldBe(["https://two.example.ir"]);
        (_address, _tenant) = (address, tenant);
        BookingLinks(await Html("/")).Distinct().ShouldBe(["https://one.example.ir"]);
    }

    [Fact]
    [Trait("Feature", "F-STU-08")]
    public async Task Booking_OnThisVerySite_HasNoButton()
    {
        await AddOffering("Wedding");
        await SaveSettings(s => s.BookingAddress = $"https://www.{new Uri(_address).Host}/book");

        (await Html("/")).ShouldNotContain("/book\"");
    }

    /// <returns>Where each booking button leads: no other link goes to these hosts.</returns>
    private static List<string> BookingLinks(string html) =>
        [.. Regex.Matches(html, "href=\"(https://[^\"]*example\\.ir[^\"]*)\"").Select(m => m.Groups[1].Value)];

    private static string TokenOf(string html) => Regex.Match(html, "name=\"token\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;

    private static string ShownCode(string html)
    {
        var shown = Code().Match(html).Groups[1].Value;
        shown.Length.ShouldBe(6);
        return string.Concat(shown.Select(digit => char.GetNumericValue(digit)));
    }

    private static async Task Enter(Visitor visitor, string link)
    {
        (await visitor.Post(link + "?handler=Send")).ShouldBeRedirectTo(link);
        (await visitor.Post(link, ("code", ShownCode(await visitor.Html(link))))).ShouldBeRedirectTo(link);
        visitor.Cookies.ShouldContainKey("orak.viewing");
    }

    private Task<string> Html(string path) => new Visitor(this).Html(path);

    private Task<Guid> AddOffering(string title, PublishStatus status = PublishStatus.Published) =>
        InTenant(s => s.GetRequiredService<OfferingService>().SaveAsync(null, new OfferingInput { Title = title, Status = status }, Ct));

    private Task<Guid> AddWork(string title, Guid? offering, Guid image, Guid? film = null, PublishStatus status = PublishStatus.Published) =>
        InTenant(s => s.GetRequiredService<PortfolioService>().SaveAsync(
            null, new PortfolioItemInput { Title = title, OfferingId = offering, ImageIds = [image], FilmId = film, IsFeatured = true, Status = status }, Ct));

    private Task<Guid> AddImage() =>
        InTenant(s => s.GetRequiredService<IMediaService>().UploadAsync("a.png", new MemoryStream(TestImages.Png(1000, 700)), Ct));

    private Task<FilmFile> Upload() => InTenant(s => s.GetRequiredService<FilmService>().UploadAsync(new MemoryStream(TestFilms.Mp4()), Ct));

    private async Task<Guid> AddFilm(string title, bool isPublic = false)
    {
        var file = await Upload();
        return await InTenant(s => s.GetRequiredService<FilmService>().SaveAsync(null, new FilmInput { Title = title, File = file, IsPublic = isPublic }, Ct));
    }

    private Task<Result> TrySaveFilm(Guid id, Action<FilmInput> change) => InScope(async s =>
    {
        var films = s.GetRequiredService<FilmService>();
        var input = (await films.GetAsync(id, Ct)).Value;
        change(input);
        return (Result)await films.SaveAsync(id, input, Ct);
    });

    private string FilmFolder => Path.Combine(site.StorageRoot, _tenant.ToString("D"), "films");

    private async Task WithOptions(Action<StudioOptions> change, Func<Task> action)
    {
        var options = site.App.Services.GetRequiredService<IOptions<StudioOptions>>().Value;
        var (storage, disk) = (options.MaxFilmStorageGigabytes, options.MinFreeDiskGigabytes);
        change(options);
        try
        {
            await action();
        }
        finally
        {
            (options.MaxFilmStorageGigabytes, options.MinFreeDiskGigabytes) = (storage, disk);
        }
    }

    private Task<Guid> AddRequest(string mobile = Mobile) => InTenant(s => s.GetRequiredService<StudioRequestService>().AddAsync(
        Guid.CreateVersion7(), StudioRequestSource.Phone, new StudioRequestInput { FullName = "Sara", Mobile = mobile }, Ct));

    /// <returns>Its path.</returns>
    private async Task<string> AddLink(Guid request, params Guid[] films)
    {
        await SaveSettings(s => s.ShowsViewingCode = true);
        await ActOnLink(request, (s, v) => s.CreateAsync(request, new ViewingLinkInput { FilmIds = films, Days = "7" }, v, Ct));
        return new Uri((await File(request)).Links.Single().Address!).AbsolutePath;
    }

    private Task<StudioSettingsInput> SaveSettings(Action<StudioSettingsInput> change) => InTenant(async s =>
    {
        var settings = s.GetRequiredService<StudioSettingsService>();
        var input = (await settings.GetAsync(Ct)).Value;
        change(input);
        return await settings.SaveAsync(input, Ct);
    });

    private async Task<IReadOnlyList<StudioRequestItem>> List(StudioRequestQueue queue = StudioRequestQueue.All) =>
        (await InTenant(s => s.GetRequiredService<StudioRequestService>().ListAsync(new StudioRequestFilter(Queue: queue), 1, Ct))).Items;

    private Task<StudioRequestFile> File(Guid id) => InTenant(s => s.GetRequiredService<StudioRequestService>().GetAsync(id, Ct));

    private async Task<Result> TryAct(Guid id, Func<StudioRequestService, byte[], Task<Result>> change)
    {
        var version = (await File(id)).Version;
        return await InScope(s => change(s.GetRequiredService<StudioRequestService>(), version));
    }

    private async Task Act(Guid id, Func<StudioRequestService, byte[], Task<Result>> change) => (await TryAct(id, change)).Error.ShouldBeNull();

    private async Task ActOnLink(Guid request, Func<ViewingLinkService, byte[], Task<Result>> change)
    {
        var version = (await File(request)).Version;
        (await InScope(s => change(s.GetRequiredService<ViewingLinkService>(), version))).Error.ShouldBeNull();
    }

    private async Task<T> InTenant<T>(Func<IServiceProvider, Task<Result<T>>> action)
    {
        Result<T>? result = null;
        await InScope(async s => (Result)(result = await action(s)));
        result!.Error.ShouldBeNull();
        return result.Value;
    }

    private async Task<Result> InScope(Func<IServiceProvider, Task<Result>> action)
    {
        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(_tenant);
        return await action(scope.ServiceProvider);
    }

    private Task Change(Func<OrakDbContext, Task> change) => InScope(async s =>
    {
        await change(s.GetRequiredService<OrakDbContext>());
        return Result.Success();
    });

    private async Task<(string Address, Guid Id)> AddTenant(Vertical vertical)
    {
        var slug = $"studio{Interlocked.Increment(ref _tenants)}";
        await using var scope = site.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();
        using var _ = scope.ServiceProvider.GetRequiredService<IPlatformOperationScope>().Begin();
        var tenant = Tenant.Create("Test studio", slug, vertical).Value;
        tenant.Activate(DateTimeOffset.UnixEpoch).Error.ShouldBeNull();
        db.AddRange(tenant, TenantDomain.ForPlatform(tenant, "orak.localhost"));
        await db.SaveChangesAsync(Ct);
        return ($"http://{slug}.orak.localhost", tenant.Id);
    }

    [GeneratedRegex("class=\"login__shown\"[^>]*>.*?<bdi[^>]*>([^<]+)</bdi>", RegexOptions.Singleline)]
    private static partial Regex Code();

    /// <summary>The public app over one database, with a user who may also use the services of the panel.</summary>
    public sealed class Site(SqlServerFixture sql) : IAsyncLifetime
    {
        internal static readonly StaffMember Owner = new(Guid.CreateVersion7(), "Owner", OwnerMobile);
        internal static readonly StaffMember Editor = new(Guid.CreateVersion7(), "Editor", "09120000002");

        public WebApplicationFactory<PublicHost> App { get; private set; } = null!;

        public HttpClient Client { get; private set; } = null!;

        public FakeTimeProvider Clock { get; } = new(TimeProvider.System.GetUtcNow());

        public string StorageRoot { get; } = Directory.CreateTempSubdirectory("orak-studio-").FullName;

        internal TestUser User { get; } = new();

        internal FakeAutomation Automation { get; } = new();

        public async ValueTask InitializeAsync()
        {
            App = WebHosts.Host<PublicHost>(
                sql.ConnectionString(SqlServerFixture.UniqueName("studiosite")),
                configure: builder => builder
                    .UseSetting("Storage:Root", StorageRoot)
                    .UseSetting("Studio:MaxFilmMegabytes", "1")
                    .UseSetting("Studio:MinFreeDiskGigabytes", "0")
                    .UseSetting("Studio:AutomationAddress", "https://api.example.test/")
                    .ConfigureTestServices(services =>
                    {
                        services.AddSingleton<TimeProvider>(Clock);
                        services.AddSingleton<ICurrentUser>(User);
                        services.AddSingleton<IStaffDirectory, FakeStaff>();
                        services.AddSingleton<IStaffNames, FakeStaff>();
                        services.AddSingleton<IAutomationSystem>(Automation);
                    }));
            Client = App.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
            await using var scope = App.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Database.MigrateAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await App.DisposeAsync();
            Directory.Delete(StorageRoot, recursive: true);
        }
    }

    internal sealed class FakeAutomation : IAutomationSystem
    {
        private readonly List<(Guid Id, string Key)> _calls = [];

        public AutomationAnswer Answer { get; set; } = new(true);

        /// <summary>By key; an unknown key gets no answer.</summary>
        public Dictionary<string, BookingAnswer> Booking { get; } = [];

        public IReadOnlyList<string> Taken(Guid id) => [.. _calls.Where(c => c.Id == id).Select(c => c.Key)];

        public Task<AutomationAnswer> SendAsync(string key, AutomationLead lead, CancellationToken ct)
        {
            _calls.Add((lead.Id, key));
            return Task.FromResult(Answer);
        }

        public Task<BookingAnswer> GetBookingAsync(string key, CancellationToken ct) =>
            Task.FromResult(Booking.GetValueOrDefault(key) ?? new BookingAnswer(false));
    }

    private sealed class FakeStaff : IStaffDirectory, IStaffNames
    {
        public Task<IReadOnlyList<StaffMember>> ListAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StaffMember>>([Site.Owner, Site.Editor]);

        public async Task<IReadOnlyDictionary<Guid, string>> FindAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
            (await ListAsync(ct)).Where(m => ids.Contains(m.Id)).ToDictionary(m => m.Id, m => m.Name);
    }

    /// <summary>A film whose sending has begun and does not go on yet.</summary>
    private sealed class HeldStream(byte[] content) : MemoryStream(content)
    {
        private readonly TaskCompletionSource _asked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _go = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Asked => _asked.Task;

        public void LetGo() => _go.TrySetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _asked.TrySetResult();
            await _go.Task.WaitAsync(cancellationToken);
            return await base.ReadAsync(buffer, cancellationToken);
        }
    }

    /// <summary>A browser that keeps the cookies.</summary>
    private sealed class Visitor(StudioSiteTests tests)
    {
        public Dictionary<string, string> Cookies { get; } = [];

        public Task<HttpResponseMessage> Get(string path, (long From, long To)? range = null, string? purpose = null) =>
            Send(HttpMethod.Get, path, null, null, range, purpose);

        public Task<HttpResponseMessage> Post(string path, params (string Name, string Value)[] fields) => Post(path, tests._address, fields);

        public Task<HttpResponseMessage> Post(string path, string origin, params (string Name, string Value)[] fields) =>
            Send(HttpMethod.Post, path, fields, origin, null, null);

        public async Task<string> Html(string path)
        {
            var response = await Get(path);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, $"{path} {response.Headers.Location}");
            return await response.Content.ReadAsStringAsync(Ct);
        }

        private async Task<HttpResponseMessage> Send(
            HttpMethod method, string path, (string Name, string Value)[]? fields, string? origin, (long From, long To)? range, string? purpose)
        {
            using var request = new HttpRequestMessage(method, tests._address + path);
            if (fields is not null)
            {
                request.Content = new FormUrlEncodedContent(fields.Select(f => KeyValuePair.Create(f.Name, f.Value)));
                request.Headers.Add("Origin", origin);
            }

            if (range is { } part)
            {
                request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(part.From, part.To);
            }

            if (purpose is not null)
            {
                request.Headers.Add("Sec-Fetch-Dest", purpose);
            }

            // To every page, also where a real one would not: the server has to refuse it by itself.
            if (Cookies.Count > 0)
            {
                request.Headers.Add("Cookie", string.Join("; ", Cookies.Select(c => $"{c.Key}={c.Value}")));
            }

            var response = await tests.Client.SendAsync(request, Ct);
            foreach (var cookie in response.Headers.TryGetValues("Set-Cookie", out var set) ? set : [])
            {
                Cookies[cookie[..cookie.IndexOf('=')]] = cookie[(cookie.IndexOf('=') + 1)..cookie.IndexOf(';')];
                cookie.ShouldContain("httponly", Case.Insensitive);
                cookie.ShouldContain("path=/v/", Case.Insensitive);
            }

            return response;
        }
    }
}
