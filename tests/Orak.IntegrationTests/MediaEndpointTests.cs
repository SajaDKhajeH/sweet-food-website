using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Services;
using Orak.Modules.Media.Storage;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-MED-05")]
public sealed class MediaEndpointTests(SqlServerFixture sql)
{
    private const string BrowserAccept = "image/avif,image/webp,image/*,*/*;q=0.8";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Image_OfTheSite_IsServedInTheBestFormatAndCachedForGood()
    {
        await using var app = Site();
        var (site, tenant) = await AddTenant(app, "photos");
        var id = await Upload(app, tenant, TestImages.Jpeg(1000, 500));
        var client = app.CreateClient();

        var modern = await Get(client, $"{site}/media/{id:N}/md", BrowserAccept);
        modern.StatusCode.ShouldBe(HttpStatusCode.OK);
        modern.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("image/webp");
        modern.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldBe("public, max-age=31536000, immutable");
        modern.Headers.Vary.ShouldBe(["Accept"]);
        modern.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        (await modern.Content.ReadAsByteArrayAsync(Ct)).AsSpan(8, 4).SequenceEqual("WEBP"u8).ShouldBeTrue();

        foreach (var accept in new[] { null, "*/*", "image/webp;q=0,image/*" })
        {
            var plain = await Get(client, $"{site}/media/{id:N}/md", accept);
            plain.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("image/jpeg", accept);
            plain.Headers.ETag.ShouldNotBe(modern.Headers.ETag);
        }

        (await Get(client, $"{site}/media/{id:N}/original", BrowserAccept))
            .Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("image/jpeg");

        var again = new HttpRequestMessage(HttpMethod.Get, $"{site}/media/{id:N}/md");
        again.Headers.Accept.ParseAdd(BrowserAccept);
        again.Headers.IfNoneMatch.Add(modern.Headers.ETag.ShouldNotBeNull());
        var unchanged = await client.SendAsync(again, Ct);
        unchanged.StatusCode.ShouldBe(HttpStatusCode.NotModified);
        unchanged.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldContain("immutable");

        var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, $"{site}/media/{id:N}/md"), Ct);
        head.StatusCode.ShouldBe(HttpStatusCode.OK);
        head.Content.Headers.ContentLength.ShouldNotBeNull().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Image_UploadedAsWebp_IsServedAsWebpToEveryone()
    {
        await using var app = Site();
        var (site, tenant) = await AddTenant(app, "webp");
        var id = await Upload(app, tenant, TestImages.Webp(100, 100));

        (await Get(app.CreateClient(), $"{site}/media/{id:N}/thumb", "image/png"))
            .Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("image/webp");
    }

    [Fact]
    public async Task Image_ThatIsNotToBeShownHere_IsNotFound()
    {
        await using var app = Site();
        var (site, tenant) = await AddTenant(app, "mine");
        var (otherSite, _) = await AddTenant(app, "other");
        var client = app.CreateClient();
        var id = await Upload(app, tenant, TestImages.Png(50, 50));
        async Task<HttpStatusCode> Status(string address) => (await client.GetAsync(address, Ct)).StatusCode;
        (await Status($"{site}/media/{id}/thumb")).ShouldBe(HttpStatusCode.OK);

        (await Status($"{otherSite}/media/{id}/thumb")).ShouldBe(HttpStatusCode.NotFound);
        (await Status($"{site}/media/{id}/huge")).ShouldBe(HttpStatusCode.NotFound);
        (await Status($"{site}/media/{Guid.CreateVersion7()}/thumb")).ShouldBe(HttpStatusCode.NotFound);
        (await Status($"{site}/media/{id}")).ShouldBe(HttpStatusCode.NotFound);
        (await Status($"{site}/media/")).ShouldBe(HttpStatusCode.NotFound);
        (await Status($"{site}/media/..%2f{id}/thumb")).ShouldBe(HttpStatusCode.NotFound);

        await Change(app, tenant, id, a => a.Status, MediaStatus.Processing);
        (await Status($"{site}/media/{id}/thumb")).ShouldBe(HttpStatusCode.NotFound);
        await Change(app, tenant, id, a => a.Status, MediaStatus.Ready);
        await Change(app, tenant, id, a => a.IsDeleted, true);
        (await Status($"{site}/media/{id}/thumb")).ShouldBe(HttpStatusCode.NotFound);
        await Change(app, tenant, id, a => a.IsDeleted, false);

        await InTenant(app, tenant, services =>
        {
            var path = services.GetRequiredService<OrakDbContext>().Set<MediaVariant>()
                .Where(v => v.Name == "thumb" && v.Format == MediaFormat.Png).Select(v => v.StoragePath).Single();
            services.GetRequiredService<IFileStorage>().Delete(path).ShouldBeTrue();
            return Task.FromResult(true);
        });
        var missing = await client.GetAsync($"{site}/media/{id}/thumb", Ct);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (missing.Headers.CacheControl?.ToString() ?? string.Empty).ShouldNotContain("immutable");
    }

    [Fact]
    public async Task Cms_ShowsTheImagesOfTheTenantToItsStaffOnly()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var editor = await cms.CreateUser("09121110031", Roles.TenantEditor);
        await cms.CreateUser("09121110032", Roles.TenantOwner);
        var tenant = await cms.TenantOf(editor);
        var id = Guid.Empty;
        await cms.InScope(async services =>
        {
            using var _ = services.GetRequiredService<ITenantContext>().BeginScope(tenant);
            id = await Store(services, TestImages.Png(50, 50));
        });
        var (mine, other) = (cms.Client(), cms.Client());
        await SignIn(mine, "09121110031");
        await SignIn(other, "09121110032");

        var response = await mine.GetAsync($"/media/{id:N}/thumb", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl.ShouldNotBeNull().Private.ShouldBeTrue();

        (await other.GetAsync($"/media/{id:N}/thumb", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var anonymous = await cms.Client().GetAsync($"/media/{id:N}/thumb", Ct);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        anonymous.Headers.Location.ShouldNotBeNull().ToString().ShouldContain("/account/login");
    }

    private static async Task<HttpResponseMessage> Get(HttpClient client, string address, string? accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        if (accept is not null)
        {
            request.Headers.Accept.ParseAdd(accept);
        }

        return await client.SendAsync(request, Ct);
    }

    private WebApplicationFactory<PublicHost> Site() => WebHosts.Host<PublicHost>(
        sql.ConnectionString(SqlServerFixture.UniqueName("media")),
        configure: builder => builder.ConfigureTestServices(services => services.AddSingleton<ICurrentUser>(
            new TestUser { UserId = Guid.CreateVersion7(), Role = Roles.TenantOwner })));

    private static async Task<(string Address, Guid TenantId)> AddTenant(WebApplicationFactory<PublicHost> app, string slug)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();
        await db.Database.MigrateAsync(Ct);
        using var _ = scope.ServiceProvider.GetRequiredService<IPlatformOperationScope>().Begin();
        var tenant = Tenant.Create($"Tenant {slug}", slug, Vertical.Bakery).Value;
        db.AddRange(tenant, TenantDomain.ForPlatform(tenant, "orak.localhost"));
        await db.SaveChangesAsync(Ct);
        return ($"http://{slug}.orak.localhost", tenant.Id);
    }

    private static async Task<T> InTenant<T>(
        WebApplicationFactory<PublicHost> app, Guid tenantId, Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = app.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(tenantId);
        return await action(scope.ServiceProvider);
    }

    private static Task<Guid> Upload(WebApplicationFactory<PublicHost> app, Guid tenantId, byte[] image) =>
        InTenant(app, tenantId, async services =>
            (await services.GetRequiredService<IMediaService>().UploadAsync("a", new MemoryStream(image), Ct)).Value);

    /// <summary>What an upload leaves behind, without a signed-in user.</summary>
    private static async Task<Guid> Store(IServiceProvider services, byte[] png)
    {
        var id = Guid.CreateVersion7();
        var path = StoragePath.For(DateTimeOffset.UnixEpoch, id, "thumb", "png");
        await services.GetRequiredService<IFileStorage>().SaveAsync(path, new MemoryStream(png), Ct);
        var asset = MediaAsset.Start(id, "a.png", MediaFormat.Png, 50, 50, new string('0', 64), path);
        asset.Complete(png.Length);
        var db = services.GetRequiredService<OrakDbContext>();
        db.Add(asset);
        db.Add(MediaVariant.Create(id, "thumb", MediaFormat.Png, 50, 50, png.Length, path));
        await db.SaveChangesAsync(Ct);
        return id;
    }

    private static Task<int> Change<TValue>(
        WebApplicationFactory<PublicHost> app,
        Guid tenantId,
        Guid id,
        System.Linq.Expressions.Expression<Func<MediaAsset, TValue>> property,
        TValue value) => InTenant(app, tenantId, async services =>
        {
            var db = services.GetRequiredService<OrakDbContext>();
            var asset = await db.Set<MediaAsset>().SingleAsync(a => a.Id == id, Ct);
            db.Entry(asset).Property(property).CurrentValue = value;
            return await db.SaveChangesAsync(Ct);
        });
}
