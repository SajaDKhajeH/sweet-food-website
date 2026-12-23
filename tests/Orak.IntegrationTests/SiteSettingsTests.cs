using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Domain;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-CNT-01")]
public sealed class SiteSettingsTests(PlatformEntitiesTests.Database database, SqlServerFixture sql)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private const string OwnerMobile = "09121110021";
    private const string EditorMobile = "09121110022";

    private readonly TenantInfo _tenant =
        new(Guid.CreateVersion7(), "parche", "Parche", Vertical.Bakery, TenantStatus.Active, null);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        database.Host.User.Role = Roles.TenantOwner;
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (null, null);
        return ValueTask.CompletedTask;
    }

    private async Task<T> InTenant<T>(TenantInfo tenant, Func<IServiceProvider, Task<T>> action)
    {
        await using var session = database.Host.Open();
        session.Services.GetRequiredService<ITenantContextAccessor>().Set(tenant);
        return await action(session.Services);
    }

    private Task<Result<SiteSettingsInput>> Load() =>
        InTenant(_tenant, s => s.GetRequiredService<SiteSettingsService>().GetAsync(Ct));

    private Task<Result<SiteSettingsInput>> Save(SiteSettingsInput input) =>
        InTenant(_tenant, s => s.GetRequiredService<SiteSettingsService>().SaveAsync(input, Ct));

    private Task<List<AuditLog>> Audit() => InTenant(
        _tenant,
        s => s.GetRequiredService<OrakDbContext>().Set<AuditLog>().AsNoTracking()
            .Where(a => a.TenantId == _tenant.Id).OrderBy(a => a.At).ToListAsync(Ct));

    [Fact]
    public async Task Get_NothingStored_StartsWithTheNameOfTheTenant()
    {
        var input = (await Load()).Value;

        input.BusinessName.ShouldBe("Parche");
        input.Version.ShouldBeNull();
    }

    [Fact]
    public async Task Save_ThenGet_ReturnsNormalizedValues()
    {
        var input = (await Load()).Value;
        input.BusinessName = " Parche Shop ";
        input.Mobile = "+989121234567";
        input.SocialLinks[SocialNetwork.Instagram] = "@parche";
        input.PrimaryColor = "#8A1C2B";
        (await Save(input)).IsSuccess.ShouldBeTrue();

        var stored = (await Load()).Value;

        stored.BusinessName.ShouldBe("Parche Shop");
        stored.Mobile.ShouldBe("09121234567");
        stored.SocialLinks.ShouldHaveSingleItem().Value.ShouldBe("https://instagram.com/parche");
        stored.PrimaryColor.ShouldBe("#8a1c2b");
        stored.Version.ShouldNotBeNull();
    }

    [Fact]
    public async Task Save_IsAuditedByFieldNameWithoutValues()
    {
        var stored = (await Save((await Load()).Value)).Value;
        stored.Phone = "02112345678";
        stored = (await Save(stored)).Value;
        (await Save(stored)).IsSuccess.ShouldBeTrue();

        // The last save changed nothing.
        (await Audit()).Select(a => (a.Action, a.DetailsJson)).ShouldBe(
            [
                ("SiteSettings.Updated", """{"fields":"*"}"""),
                ("SiteSettings.Updated", """{"fields":"Phone"}"""),
            ],
            ignoreOrder: true);
    }

    [Fact]
    [Trait("Feature", "F-CNT-17")]
    public async Task Save_SeveralWrongFields_NamesThemAll()
    {
        var input = (await Load()).Value;
        (input.BusinessName, input.Phone, input.Email) = (" ", "x", "x");

        var error = (await Save(input)).Error.ShouldNotBeNull();

        error.Others.Prepend(error).Select(e => e.Details!["field"]).ShouldBe(["BusinessName", "Phone", "Email"], ignoreOrder: true);
    }

    [Fact]
    public async Task Save_FormFilledBeforeAnotherSave_IsAConflict()
    {
        (await Save((await Load()).Value)).IsSuccess.ShouldBeTrue();
        var (first, second) = ((await Load()).Value, (await Load()).Value);
        first.Tagline = "first";
        second.Tagline = "second";

        (await Save(first)).IsSuccess.ShouldBeTrue();

        (await Save(second)).Error.ShouldNotBeNull().Code.ShouldBe("content.site_settings.conflict");
        (await Load()).Value.Tagline.ShouldBe("first");
    }

    // A Blazor circuit keeps one service and one context for as long as the page is open.
    [Fact]
    public async Task Save_AgainInTheSameScope_WorksAfterAFailureAndAfterAChangeElsewhere()
    {
        await InTenant(_tenant, async services =>
        {
            var service = services.GetRequiredService<SiteSettingsService>();
            var input = (await service.SaveAsync((await service.GetAsync(Ct)).Value, Ct)).Value;

            input.Email = "wrong";
            (await service.SaveAsync(input, Ct)).IsSuccess.ShouldBeFalse();
            input.Email = "shop@example.ir";
            input = (await service.SaveAsync(input, Ct)).Value;

            var elsewhere = (await Load()).Value;
            elsewhere.Tagline = "elsewhere";
            (await Save(elsewhere)).IsSuccess.ShouldBeTrue();

            (await service.SaveAsync(input, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("content.site_settings.conflict");
            var reloaded = (await service.GetAsync(Ct)).Value;
            reloaded.Tagline.ShouldBe("elsewhere");
            (await service.SaveAsync(reloaded, Ct)).IsSuccess.ShouldBeTrue();
            return true;
        });
    }

    [Fact]
    public async Task Save_Logo_IsKeptOnlyIfItIsAnImageOfTheTenant()
    {
        var other = _tenant with { Id = Guid.CreateVersion7(), Slug = "other" };
        database.Host.User.UserId = Guid.CreateVersion7();
        Task<Result<Guid>> Upload(TenantInfo tenant) => InTenant(tenant, s => s.GetRequiredService<IMediaService>()
            .UploadAsync("logo.png", new MemoryStream(TestImages.Png(300, 100)), Ct));
        var (mine, foreign) = ((await Upload(_tenant)).Value, (await Upload(other)).Value);
        var input = (await Load()).Value;

        foreach (var wrong in new[] { foreign, Guid.CreateVersion7() })
        {
            input.LogoMediaId = wrong;
            var error = (await Save(input)).Error.ShouldNotBeNull();
            error.Code.ShouldBe("content.site_settings.logo_not_found");
            error.Details.ShouldNotBeNull()[SiteSettingsService.ErrorField].ShouldBe("LogoMediaId");
        }

        input.LogoMediaId = mine;
        (await Save(input)).IsSuccess.ShouldBeTrue();

        (await Load()).Value.LogoMediaId.ShouldBe(mine);
        var site = await InTenant(_tenant, s => s.GetRequiredService<ISiteProfileReader>().GetAsync(Ct));
        site.Logo.ShouldBe(new MediaImage(mine, 300, 100, string.Empty));
    }

    [Fact]
    [Trait("Feature", "F-CNT-18")]
    public async Task Save_IconOfANetwork_IsKeptOnlyIfItIsAnImageOfTheTenant()
    {
        var other = _tenant with { Id = Guid.CreateVersion7(), Slug = "other" };
        database.Host.User.UserId = Guid.CreateVersion7();
        Task<Result<Guid>> Upload(TenantInfo tenant) => InTenant(tenant, s => s.GetRequiredService<IMediaService>()
            .UploadAsync("icon.png", new MemoryStream(TestImages.Png(64, 64)), Ct));
        var (mine, foreign) = ((await Upload(_tenant)).Value, (await Upload(other)).Value);
        var input = (await Load()).Value;
        input.LogoMediaId = mine;
        input.SocialLinks[SocialNetwork.Telegram] = "parche";

        foreach (var wrong in new[] { foreign, Guid.CreateVersion7() })
        {
            input.SocialIcons[SocialNetwork.Telegram] = wrong;
            var error = (await Save(input)).Error.ShouldNotBeNull();
            error.Code.ShouldBe("content.site_settings.social_icon_not_found");
            error.Details.ShouldNotBeNull()[SiteSettingsService.ErrorField].ShouldBe("TelegramIcon");
        }

        // The same image twice, as the logo and as an icon.
        input.SocialIcons[SocialNetwork.Telegram] = mine;
        (await Save(input)).IsSuccess.ShouldBeTrue();

        (await Load()).Value.SocialIcons.ShouldHaveSingleItem().Value.ShouldBe(mine);
        var site = await InTenant(_tenant, s => s.GetRequiredService<ISiteProfileReader>().GetAsync(Ct));
        site.SocialLinks.ShouldBe([new SocialLink(SocialNetwork.Telegram, "https://t.me/parche", mine)]);
    }

    [Theory]
    [InlineData(Roles.TenantEditor)]
    [InlineData(Roles.SuperAdmin)]
    [InlineData(null)]
    public async Task GetAndSave_NotTheOwner_AreRefused(string? role)
    {
        database.Host.User.Role = role;

        (await Load()).Error.ShouldNotBeNull().Code.ShouldBe("identity.access.denied");
        (await Save(new SiteSettingsInput { BusinessName = "Mine" }))
            .Error.ShouldNotBeNull().Code.ShouldBe("identity.access.denied");
    }

    [Fact]
    public async Task SettingsPage_OpensForTheOwnerOnly()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await cms.CreateUser(OwnerMobile, Roles.TenantOwner);
        await cms.CreateUser(EditorMobile, Roles.TenantEditor);
        var (owner, editor) = (cms.Client(), cms.Client());
        await SignIn(owner, OwnerMobile);
        await SignIn(editor, EditorMobile);

        var page = await owner.GetAsync("/settings", Ct);
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await page.Content.ReadAsStringAsync(Ct)).ShouldContain("value=\"Sweet\"");
        (await owner.GetStringAsync("/", Ct)).ShouldContain("href=\"/settings\"");

        (await editor.GetAsync("/settings", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await editor.GetStringAsync("/", Ct)).ShouldNotContain("href=\"/settings\"");
    }

    [Fact]
    public async Task PublicSite_ShowsTheSettingsOfItsOwnTenant()
    {
        await using var app = WebHosts.Host<PublicHost>(sql.ConnectionString(SqlServerFixture.UniqueName("site")));
        var styled = await AddSite(app, "styled", new SiteSettingsInput
        {
            BusinessName = "Styled & Co",
            Tagline = "Best cloth",
            Phone = "02112345678",
            Email = "shop@example.ir",
            Address = "Tehran 12",
            SocialLinks = { [SocialNetwork.Telegram] = "styled" },
            PrimaryColor = "#8a1c2b",
            NotificationMobile = "09129876543",
        });
        var plain = await AddSite(app, "plain", null);
        var client = app.CreateClient();

        var html = await client.GetStringAsync($"{styled}/", Ct);
        html.ShouldContain("Styled &amp; Co</title>");
        html.ShouldContain("Best cloth");
        html.ShouldContain("href=\"tel:02112345678\"");
        html.ShouldContain("href=\"mailto:shop@example.ir\"");
        html.ShouldContain("href=\"https://t.me/styled\"");
        var stylesheet = Regex.Match(html, "href=\"(/theme\\.css\\?v=8a1c2b-[0-9a-f]{6})\"").Groups[1].Value;
        html.ShouldNotContain("09129876543");

        var css = await client.GetAsync(styled + stylesheet, Ct);
        css.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("text/css");
        css.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldContain("immutable");
        var rules = await css.Content.ReadAsStringAsync(Ct);
        rules.ShouldContain(":root { --color-primary: #8a1c2b; }");
        rules.ShouldContain($":root[data-theme=\"dark\"] {{ --color-primary: #{stylesheet[^6..]}; }}");
        (await client.GetAsync($"{styled}/theme.css?v=000000", Ct))
            .Headers.CacheControl.ShouldNotBeNull().NoCache.ShouldBeTrue();

        var other = await client.GetStringAsync($"{plain}/", Ct);
        other.ShouldContain("Tenant plain</title>");
        other.ShouldNotContain("/theme.css?v=");
        other.ShouldNotContain("t.me");
        (await client.GetAsync(plain + stylesheet, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<string> AddSite(WebApplicationFactory<PublicHost> app, string slug, SiteSettingsInput? settings)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();
        await db.Database.MigrateAsync(Ct);

        var tenant = Tenant.Create($"Tenant {slug}", slug, Vertical.Bakery).Value;
        using (scope.ServiceProvider.GetRequiredService<IPlatformOperationScope>().Begin())
        {
            db.AddRange(tenant, TenantDomain.ForPlatform(tenant, "orak.localhost"));
            await db.SaveChangesAsync(Ct);
        }

        if (settings is not null)
        {
            using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(tenant.Id);
            db.Add(SiteSettings.Create(SiteSettingsValidator.Validate(settings).Value));
            await db.SaveChangesAsync(Ct);
        }

        return $"http://{slug}.orak.localhost";
    }
}
