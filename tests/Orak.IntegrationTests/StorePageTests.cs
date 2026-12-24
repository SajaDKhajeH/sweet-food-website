using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-SHP-12")]
public sealed class StorePageTests(PlatformEntitiesTests.Database database, SqlServerFixture sql)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private readonly Guid _tenant = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (Roles.TenantOwner, Guid.CreateVersion7());
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (null, null);
        return ValueTask.CompletedTask;
    }

    private async Task<T> Run<T>(Func<StorePageService, Task<T>> action, Guid? tenant = null)
    {
        await using var session = database.Host.Open(tenant ?? _tenant);
        return await action(session.Services.GetRequiredService<StorePageService>());
    }

    private Task<Result<Guid>> Save(StorePageInput input, Guid? id = null, Guid? tenant = null) =>
        Run(s => s.SaveAsync(id, input, Ct), tenant);

    private async Task<Guid> Add(string name) => (await Save(new StorePageInput { Title = name })).Value;

    private async Task<string[]> Names() => [.. (await Run(s => s.ListAsync(Ct))).Value.Select(c => c.Title)];

    [Fact]
    public async Task Save_NewPage_IsNormalizedSanitizedAndReadBack()
    {
        var id = (await Save(new StorePageInput
        {
            Title = "  Velvet  Curtain ",
            BodyHtml = "<p onclick=\"x()\">Soft</p><script>alert(1)</script>",
            Status = PublishStatus.Published,
            SeoTitle = " Buy velvet ",
        })).Value;

        var stored = (await Run(s => s.GetAsync(id, Ct))).Value;

        stored.Slug.ShouldBe("velvet-curtain");
        stored.BodyHtml.ShouldBe("<p>Soft</p>");
        stored.Status.ShouldBe(PublishStatus.Published);
        stored.SeoTitle.ShouldBe("Buy velvet");
        stored.SeoDescription.ShouldBeNull();
    }

    [Fact]
    public async Task Save_SlugOfAnotherPage_IsRefusedWithinTheTenantOnly()
    {
        var first = await Add("Velvet");

        var error = (await Save(new StorePageInput { Title = "Other", Slug = "VELVET" })).Error.ShouldNotBeNull();
        error.Code.ShouldBe("shop.catalog.slug_taken");
        error.Details.ShouldNotBeNull()[StorePageService.ErrorField].ShouldBe("Slug");

        (await Save(new StorePageInput { Title = "Velvet" }, first)).IsSuccess.ShouldBeTrue();
        (await Save(new StorePageInput { Title = "Velvet" }, tenant: Guid.CreateVersion7())).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Save_SameSlugAtTheSameMoment_GivesOnePageAndNoCrash()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Save(new StorePageInput { Title = "Silk" })));

        results.Count(r => r.IsSuccess).ShouldBe(1);
        results.Where(r => !r.IsSuccess).ShouldAllBe(r => r.Error!.Code == "shop.catalog.slug_taken");
    }

    [Fact]
    public async Task Save_WrongInput_NamesTheField()
    {
        var cases = new (StorePageInput Input, string Code, string Field)[]
        {
            (new() { Title = " " }, "shop.catalog.name_required", "Title"),
            (new() { Title = "\u200c" }, "shop.catalog.name_required", "Title"),
            (new() { Title = new string('a', 201) }, "shop.catalog.text_too_long", "Title"),
            (new() { Title = "a", Slug = "!!" }, "shop.catalog.slug_invalid", "Slug"),
            (new() { Title = "a", Status = 0 }, "shop.catalog.status_invalid", "Status"),
            (new() { Title = "a", SeoDescription = new string('a', 501) }, "shop.catalog.text_too_long", "SeoDescription"),
            (new() { Title = "a", BodyHtml = new string('a', 50_001) }, "shop.catalog.text_too_long", "BodyHtml"),
            (new() { Title = "a", Status = PublishStatus.Published }, "shop.page.empty", "BodyHtml"),
            (new() { Title = "a", Status = PublishStatus.Published, BodyHtml = "<p>Open [[hours]]</p>" }, "shop.page.has_placeholder", "BodyHtml"),
        };

        foreach (var (input, code, field) in cases)
        {
            var error = (await Save(input)).Error.ShouldNotBeNull();
            (error.Code, error.Details.ShouldNotBeNull()[StorePageService.ErrorField]).ShouldBe((code, field));
        }

        (await Names()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Place_MovesTheOthersAndStopsAtTheEnds()
    {
        var a = await Add("a");
        await Add("b");
        var c = await Add("c");
        (await Names()).ShouldBe(["a", "b", "c"]);

        (await Run(s => s.PlaceAsync(c, 1, Ct))).IsSuccess.ShouldBeTrue();
        (await Names()).ShouldBe(["a", "c", "b"]);
        (await Run(s => s.PlaceAsync(a, -1, Ct))).IsSuccess.ShouldBeTrue();
        (await Names()).ShouldBe(["a", "c", "b"]);
        (await Run(s => s.PlaceAsync(a, 99, Ct))).IsSuccess.ShouldBeTrue();
        (await Names()).ShouldBe(["c", "b", "a"]);
    }

    [Fact]
    public async Task StatusChangesAndDeletion_AreAudited()
    {
        var id = await Add("Silk");
        await Save(new StorePageInput { Title = "Silk 2" }, id);
        await Save(new StorePageInput { Title = "Silk 2", BodyHtml = "x", Status = PublishStatus.Published }, id);
        (await Run(s => s.DeleteAsync(id, Ct))).IsSuccess.ShouldBeTrue();

        (await Names()).ShouldBeEmpty();
        await using var session = database.Host.Open(_tenant);
        (await session.Db.Set<AuditLog>().AsNoTracking().Where(l => l.EntityId == id).OrderBy(l => l.Id).ToListAsync(Ct))
            .Select(l => (l.Action, l.DetailsJson)).ShouldBe(
                [
                    ("StorePage.StatusChanged", """{"name":"Silk","from":"-","to":"Draft"}"""),
                    ("StorePage.StatusChanged", """{"name":"Silk 2","from":"Draft","to":"Published"}"""),
                    ("StorePage.Deleted", """{"name":"Silk 2"}"""),
                ],
                ignoreOrder: true);
    }

    [Fact]
    public async Task PageOfAnotherTenant_IsNotFound()
    {
        var id = await Add("Silk");
        var other = Guid.CreateVersion7();

        string? Code(Result result) => result.Error?.Code;
        Code(await Run(s => s.GetAsync(id, Ct), other)).ShouldBe("shop.page.not_found");
        Code(await Save(new StorePageInput { Title = "Mine" }, id, other)).ShouldBe("shop.page.not_found");
        Code(await Run(s => s.PlaceAsync(id, 0, Ct), other)).ShouldBe("shop.page.not_found");
        Code(await Run(s => s.DeleteAsync(id, Ct), other)).ShouldBe("shop.page.not_found");
        (await Names()).ShouldBe(["Silk"]);
    }

    [Fact]
    public async Task Roles_EditorEditsButOnlyTheOwnerDeletes()
    {
        var id = await Add("Silk");

        database.Host.User.Role = Roles.TenantEditor;
        (await Save(new StorePageInput { Title = "Silk 2" }, id)).IsSuccess.ShouldBeTrue();
        (await Run(s => s.DeleteAsync(id, Ct))).Error.ShouldNotBeNull().Code.ShouldBe("identity.access.denied");

        database.Host.User.Role = null;
        (await Run(s => s.ListAsync(Ct))).IsSuccess.ShouldBeFalse();
        (await Run(s => s.GetAsync(id, Ct))).IsSuccess.ShouldBeFalse();
        (await Save(new StorePageInput { Title = "x" })).IsSuccess.ShouldBeFalse();
        (await Run(s => s.PlaceAsync(id, 0, Ct))).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task ShopPages_ExistForAShopOnly()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var shop = await cms.CreateTenant(vertical: Vertical.FabricShop);
        await cms.CreateUser("09121110141", Roles.TenantEditor, tenantId: shop);
        await cms.CreateUser("09121110142", Roles.TenantOwner);
        var (seller, baker) = (cms.Client(), cms.Client());
        await SignIn(seller, "09121110141");
        await SignIn(baker, "09121110142");

        foreach (var page in new[] { "/shop/pages", "/shop/pages/new" })
        {
            (await seller.GetAsync(page, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, page);
            (await baker.GetAsync(page, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound, page);
        }

        (await seller.GetStringAsync("/", Ct)).ShouldContain("href=\"/shop/pages\"");
        (await baker.GetStringAsync("/", Ct)).ShouldNotContain("href=\"/shop/pages\"");
        (await seller.GetAsync("/bakery/products", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
