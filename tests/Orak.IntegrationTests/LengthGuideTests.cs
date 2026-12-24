using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-SHP-44")]
public sealed class LengthGuideTests(PlatformEntitiesTests.Database database, SqlServerFixture sql)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private readonly Guid _tenant = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (Roles.TenantEditor, Guid.CreateVersion7());
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (null, null);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Save_IsForThisShopOnly_AndIsAudited()
    {
        (await Read(_tenant)).ShouldBe(LengthGuideNumbers.First);
        var input = await Get();
        input.Version.ShouldBeNull();
        (input.Garments[0].Narrow, input.Garments[1].IsShown, input.PatternPercent) = ("2/75", false, "\u06F1\u06F5");

        var saved = (await Save(input)).Value;

        saved.Garments[0].Narrow.ShouldBe("\u06F2\u066B\u06F7\u06F5");
        saved.Version.ShouldNotBeNull();
        var numbers = (await Read(_tenant)).ShouldNotBeNull();
        (numbers.Garments[0].Narrow, numbers.Garments[1].IsShown, numbers.PatternPercent).ShouldBe((2.75m, false, 15));
        (await Read(Guid.CreateVersion7())).ShouldBe(LengthGuideNumbers.First);

        // Nothing new is not a change.
        (await Save(saved)).IsSuccess.ShouldBeTrue();
        saved.IsShown = false;
        (await Save(saved)).IsSuccess.ShouldBeTrue();
        (await Read(_tenant)).ShouldBeNull();
        await using var session = database.Host.Open(_tenant);
        (await session.Db.Set<AuditLog>().CountAsync(l => l.TenantId == _tenant && l.Action == "LengthGuide.Updated", Ct)).ShouldBe(2);
    }

    [Fact]
    public async Task Save_OverAChangeOfSomebodyElse_IsRefused()
    {
        var (mine, theirs) = (await Get(), await Get());
        var saved = (await Save(theirs)).Value;

        // Both opened it before anybody had saved the first numbers.
        mine.PatternPercent = "20";
        (await Save(mine)).Error!.Code.ShouldBe("shop.settings.conflict");

        var old = saved.Version;
        saved.PatternPercent = "30";
        (await Save(saved)).IsSuccess.ShouldBeTrue();
        saved.Version = old;
        (await Save(saved)).Error!.Code.ShouldBe("shop.settings.conflict");
        (await Read(_tenant))!.PatternPercent.ShouldBe(30);
    }

    [Fact]
    public async Task Service_NeedsAUserWhoMayEditTheCatalogue()
    {
        var input = await Get();
        database.Host.User.Role = null;

        (await Save(input)).Error!.Code.ShouldBe("identity.access.denied");
        (await Run<LengthGuideService, Result<LengthGuideInput>>(s => s.GetAsync(Ct))).Error!.Code.ShouldBe("identity.access.denied");
    }

    [Fact]
    public async Task Page_IsForTheStaffOfAShop()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var shop = await cms.CreateTenant(vertical: Vertical.FabricShop);
        await cms.CreateUser("09121110161", Roles.TenantEditor, tenantId: shop);
        await cms.CreateUser("09121110162", Roles.TenantOwner);
        await cms.CreateUser("09121110163", Roles.TenantOwner, tenantId: await cms.CreateTenant(vertical: Vertical.GeneralShop));
        var (editor, baker, grocer) = (cms.Client(), cms.Client(), cms.Client());
        await SignIn(editor, "09121110161");
        await SignIn(baker, "09121110162");
        await SignIn(grocer, "09121110163");

        (await editor.GetAsync("/shop/length-guide", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await editor.GetStringAsync("/", Ct)).ShouldContain("href=\"/shop/length-guide\"");
        (await baker.GetAsync("/shop/length-guide", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await grocer.GetAsync("/shop/length-guide", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await grocer.GetStringAsync("/", Ct)).ShouldNotContain("href=\"/shop/length-guide\"");
    }

    private async Task<T> Run<TService, T>(Func<TService, Task<T>> action, Guid? tenant = null)
        where TService : notnull
    {
        await using var session = database.Host.Open(tenant ?? _tenant);
        return await action(session.Services.GetRequiredService<TService>());
    }

    private Task<LengthGuideNumbers?> Read(Guid tenant) => Run<LengthGuideReader, LengthGuideNumbers?>(r => r.FindAsync(Ct), tenant);

    private async Task<LengthGuideInput> Get() => (await Run<LengthGuideService, Result<LengthGuideInput>>(s => s.GetAsync(Ct))).Value;

    private Task<Result<LengthGuideInput>> Save(LengthGuideInput input) =>
        Run<LengthGuideService, Result<LengthGuideInput>>(s => s.SaveAsync(input, Ct));
}
