using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Services;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-SHP-05")]
public sealed class ShopSettingsTests(PlatformEntitiesTests.Database database, SqlServerFixture sql)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private const string Secret = "1344b5d4-0048-11e8-94db-005056a205be";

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

    [Fact]
    public async Task Save_KeepsTheTextsNormalized()
    {
        var saved = (await Save(s => (s.HeroTitle, s.HeroText, s.ENamadId, s.ENamadCode) = ("  Fine fabric ", " ", "۱۲۳", "aB9"))).Value;

        (saved.HeroTitle, saved.HeroText, saved.ENamadId, saved.ENamadCode).ShouldBe(("Fine fabric", null, "123", "aB9"));
        (await Settings()).HeroTitle.ShouldBe("Fine fabric");
    }

    [Fact]
    public async Task MerchantCode_IsEncryptedAndNeverReadBackOrAudited()
    {
        var saved = (await Save(s => s.MerchantCode = Secret)).Value;
        (saved.MerchantCode, saved.HasMerchantCode).ShouldBe((null, true));
        (await Save(s => s.HeroTitle = "x")).Value.HasMerchantCode.ShouldBeTrue();

        await using (var session = database.Host.Open(_tenant))
        {
            var stored = (await session.Db.Set<ShopSettings>().SingleAsync(Ct)).GatewayCredentialsProtected.ShouldNotBeNull();
            stored.ShouldNotContain(Secret);
            var provider = session.Services.GetRequiredService<IDataProtectionProvider>();
            GatewayCredentials.For(provider, _tenant).Unprotect(stored).ShouldBe(Secret);
            Should.Throw<System.Security.Cryptography.CryptographicException>(
                () => GatewayCredentials.For(provider, Guid.CreateVersion7()).Unprotect(stored));

            var details = await session.Db.Set<AuditLog>().Where(l => l.TenantId == _tenant && l.Action == "ShopSettings.Updated")
                .Select(l => l.DetailsJson).ToListAsync(Ct);
            details.Count.ShouldBe(2);
            details.ShouldAllBe(d => !d!.Contains(Secret, StringComparison.Ordinal) && !d.Contains(stored, StringComparison.Ordinal));
        }

        (await Save(s => s.RemoveMerchantCode = true)).Value.HasMerchantCode.ShouldBeFalse();
    }

    [Theory]
    [Trait("Feature", "F-SHP-64")]
    [InlineData(OnlinePaymentMethod.SnappPay)]
    [InlineData(OnlinePaymentMethod.Digipay)]
    public async Task Instalments_NeedAllCodes_WhichStayEncrypted(OnlinePaymentMethod method)
    {
        InstallmentInput Of(ShopSettingsInput input) => method == OnlinePaymentMethod.SnappPay ? input.SnappPay : input.Digipay;
        void Type(ShopSettingsInput input) =>
            (Of(input).ClientId, Of(input).ClientSecret, Of(input).UserName, Of(input).Password) = (" shop ", Secret, "user", "p:a+s/s");
        async Task<string> Refused(Action<ShopSettingsInput> change)
        {
            var error = (await Save(change)).Error.ShouldNotBeNull();
            return $"{error.Code} {error.Details![ShopSettingsService.ErrorField]}";
        }

        Of((await Settings())).IsAvailable.ShouldBeTrue();
        (await Refused(s => Of(s).IsOffered = true)).ShouldBe($"shop.settings.installment_needs_codes {method}.IsOffered");
        (await Refused(s => Of(s).ClientId = "shop")).ShouldBe($"shop.settings.installment_code_invalid {method}.ClientSecret");
        (await Refused(s =>
        {
            Type(s);
            Of(s).ClientId = "a:b";
        })).ShouldBe($"shop.settings.installment_code_invalid {method}.ClientId");

        var saved = Of((await Save(s =>
        {
            Type(s);
            Of(s).IsOffered = true;
        })).Value);
        (saved.IsOffered, saved.HasCredentials, saved.ClientId, saved.ClientSecret, saved.UserName, saved.Password)
            .ShouldBe((true, true, null, null, null, null));

        // They stay without typing them again, and the other method has none.
        var later = (await Save(s => s.HeroTitle = "x")).Value;
        Of(later).HasCredentials.ShouldBeTrue();
        (later.SnappPay.HasCredentials && later.Digipay.HasCredentials).ShouldBeFalse();

        await using (var session = database.Host.Open(_tenant))
        {
            var stored = (await session.Db.Set<ShopSettings>().SingleAsync(Ct)).CredentialsOf(method).ShouldNotBeNull();
            stored.ShouldNotContain(Secret);
            var provider = session.Services.GetRequiredService<IDataProtectionProvider>();
            InstallmentCredentials.Read(GatewayCredentials.For(provider, _tenant, method).Unprotect(stored))
                .ShouldBe(new InstallmentCredentials("shop", Secret, "user", "p:a+s/s"));
            Should.Throw<System.Security.Cryptography.CryptographicException>(
                () => GatewayCredentials.For(provider, Guid.CreateVersion7(), method).Unprotect(stored));
            Should.Throw<System.Security.Cryptography.CryptographicException>(
                () => GatewayCredentials.For(provider, _tenant).Unprotect(stored));
            (await session.Db.Set<AuditLog>().Where(l => l.TenantId == _tenant).Select(l => l.DetailsJson).ToListAsync(Ct))
                .ShouldAllBe(d => d == null || !d.Contains(Secret, StringComparison.Ordinal));
        }

        (await Refused(s => Of(s).RemoveCredentials = true)).ShouldBe($"shop.settings.installment_needs_codes {method}.IsOffered");
        Of((await Save(s => (Of(s).RemoveCredentials, Of(s).IsOffered) = (true, false))).Value).HasCredentials.ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-SHP-64")]
    public async Task LongestCodes_FitEncrypted()
    {
        var longest = new string('+', ShopSettingsInput.CodeMaxLength);
        (await Save(s =>
        {
            s.Digipay = new InstallmentInput { ClientId = longest, ClientSecret = longest, UserName = longest, Password = longest };
        })).Value.Digipay.HasCredentials.ShouldBeTrue();
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task ShownLoginCode_IsRefusedWithARealGateway()
    {
        var options = await Run<Microsoft.Extensions.Options.IOptions<PaymentOptions>, PaymentOptions>(o => Task.FromResult(o.Value));
        var saved = (await Save(s => s.ShowsLoginCode = true)).Value;
        (saved.CanShowLoginCode, saved.ShowsLoginCode).ShouldBe((true, true));
        options.Provider = PaymentOptions.ZarinpalProvider;
        try
        {
            var settings = await Settings();
            (settings.CanShowLoginCode, settings.ShowsLoginCode).ShouldBe((false, false));
            (await Save(s => s.ShowsLoginCode = true)).Error!.Code.ShouldBe("shop.settings.login_code_stays_hidden");

            // Everything else can be saved, which also turns it off.
            (await Save(s => s.HeroTitle = "x")).IsSuccess.ShouldBeTrue();
        }
        finally
        {
            options.Provider = PaymentOptions.FakeProvider;
        }

        (await Settings()).ShowsLoginCode.ShouldBeFalse();
    }

    [Fact]
    public async Task Setup_FollowsTheData_AndIsForTheOwner()
    {
        Task<Result<ShopSetup>> Read() => AsTenant<ShopSetupReader, Result<ShopSetup>>(s => s.GetAsync(Ct));

        var none = new ShopSetupPage(null, false);
        (await Read()).Value.ShouldBe(new ShopSetup(false, false, false, none, none, false, false, false, false, false, false));

        await Save(s => s.MerchantCode = Secret);
        await AddShipping("Post");
        var terms = (await SavePage(null, "terms", PublishStatus.Published)).Value;
        var returns = (await SavePage(null, "returns", PublishStatus.Draft)).Value;
        (await Read()).Value.ShouldBe(new ShopSetup(
            false, false, true, new ShopSetupPage(terms, true), new ShopSetupPage(returns, false), true, false, false, false, false, false));
        await SavePage(returns, "returns", PublishStatus.Published);
        await Save(s => s.IsOnlineOrderingEnabled = true);
        var setup = (await Read()).Value;
        setup.ShouldBe(new ShopSetup(
            false, false, true, new ShopSetupPage(terms, true), new ShopSetupPage(returns, true), true, true, false, false, false, false));
        (setup.DoneCount, setup.StepCount, setup.IsComplete).ShouldBe((4, 8, false));

        (await AsTenant<SiteSettingsService, Result<SiteSettingsInput>>(async s =>
        {
            var site = (await s.GetAsync(Ct)).Value;
            (site.Mobile, site.Address, site.NotificationMobile) = ("09121234567", "Tehran", "09121234567");
            return await s.SaveAsync(site, Ct);
        })).IsSuccess.ShouldBeTrue();
        setup = (await Read()).Value;
        (setup.HasContact, setup.HasNotificationMobile, setup.DoneCount).ShouldBe((true, true, 6));

        database.Host.User.Role = Roles.TenantEditor;
        (await Read()).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task OnlineOrdering_NeedsGatewayShippingAndPages_AndKeepsThem()
    {
        Task<Result<ShopSettingsInput>> Enable() => Save(s => s.IsOnlineOrderingEnabled = true);
        static string Code(Result result)
        {
            var error = result.Error.ShouldNotBeNull();
            return $"{error.Code} {error.Details?[ShopSettingsService.ErrorField]}";
        }

        Code(await Enable()).ShouldBe("shop.settings.ordering_needs_gateway IsOnlineOrderingEnabled");
        await Save(s => s.MerchantCode = Secret);
        var post = await AddShipping("Post", isActive: false);
        Code(await Enable()).ShouldBe("shop.settings.ordering_needs_shipping IsOnlineOrderingEnabled");
        await SaveShipping(post, "Post");
        var terms = await SavePage(null, "terms", PublishStatus.Published);
        var returns = await SavePage(null, "returns", PublishStatus.Draft);
        Code(await Enable()).ShouldBe("shop.settings.ordering_needs_pages IsOnlineOrderingEnabled");
        (await Settings()).IsOnlineOrderingEnabled.ShouldBeFalse();
        await SavePage(returns.Value, "returns", PublishStatus.Published);

        (await Enable()).Value.IsOnlineOrderingEnabled.ShouldBeTrue();

        // None of them can be taken away while it is on.
        Code(await Save(s => s.RemoveMerchantCode = true)).ShouldBe("shop.settings.ordering_needs_gateway IsOnlineOrderingEnabled");
        Code(await SaveShipping(post, "Post", isActive: false)).ShouldBe("shop.shipping.needed IsActive");
        Code(await Shipping(s => s.DeleteAsync(post, Ct))).ShouldBe("shop.shipping.needed ");
        Code(await SavePage(terms.Value, "terms", PublishStatus.Archived)).ShouldBe("shop.page.needed Status");
        Code(await SavePage(terms.Value, "rules", PublishStatus.Published)).ShouldBe("shop.page.needed Slug");
        Code(await Run<StorePageService, Result>(s => s.DeleteAsync(terms.Value, Ct))).ShouldBe("shop.page.needed ");

        // Another active method makes the first one free to go; without ordering everything is.
        await AddShipping("Courier");
        (await Shipping(s => s.DeleteAsync(post, Ct))).IsSuccess.ShouldBeTrue();
        await Save(s => s.IsOnlineOrderingEnabled = false);
        (await SavePage(terms.Value, "terms", PublishStatus.Draft)).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData("12 34", null, null, "shop.settings.merchant_code_invalid", "MerchantCode")]
    [InlineData(null, "12a", "x", "shop.settings.trust_badge_invalid", "ENamadId")]
    [InlineData(null, "12", null, "shop.settings.trust_badge_invalid", "ENamadCode")]
    [InlineData(null, null, "x", "shop.settings.trust_badge_invalid", "ENamadId")]
    [InlineData(null, "12", "<b>", "shop.settings.trust_badge_invalid", "ENamadCode")]
    public async Task Save_WrongInput_NamesTheField(string? merchant, string? badgeId, string? badgeCode, string code, string field)
    {
        var error = (await Save(s => (s.MerchantCode, s.ENamadId, s.ENamadCode) = (merchant, badgeId, badgeCode))).Error.ShouldNotBeNull();

        (error.Code, error.Details.ShouldNotBeNull()[ShopSettingsService.ErrorField]).ShouldBe((code, field));
    }

    [Theory]
    [Trait("Feature", "F-SHP-63")]
    [InlineData(" 6852314 ", "6852314")]
    [InlineData("<meta name=\"enamad\" content=\"6852314\" />", "6852314")]
    [InlineData("<META content='ab-12' name='enamad'>", "ab-12")]
    [InlineData("6852314.txt", "6852314")]
    [InlineData("", null)]
    public async Task DomainProof_IsTakenOutOfWhatENamadShows(string typed, string? code) =>
        (await Save(s => s.ENamadProof = typed)).Value.ENamadProof.ShouldBe(code);

    [Theory]
    [Trait("Feature", "F-SHP-63")]
    [InlineData("a b")]
    [InlineData("\"><script>")]
    [InlineData("<meta name=\"enamad\" content=\"a&quot;b\">")]
    [InlineData("../robots.txt")]
    public async Task DomainProof_ThatIsNoCode_IsRefused(string typed) =>
        (await Save(s => s.ENamadProof = typed)).Error!.Code.ShouldBe("shop.settings.domain_proof_invalid");

    [Fact]
    public async Task Save_OverAChangeOfSomebodyElse_IsRefused()
    {
        var mine = (await Save(s => s.HeroTitle = "a")).Value;
        await Save(s => s.HeroTitle = "b");

        mine.HeroTitle = "c";
        (await Run<ShopSettingsService, Result>(async s => await s.SaveAsync(mine, Ct))).Error!.Code.ShouldBe("shop.settings.conflict");
        (await Save(s => s.HeroMediaId = Guid.CreateVersion7())).Error!.Code.ShouldBe("shop.catalog.image_not_found");
        (await Settings()).HeroTitle.ShouldBe("b");
    }

    [Fact]
    public async Task Shipping_IsAddedChangedMovedAndDeleted()
    {
        var post = await AddShipping("Post", "۴۵٬۰۰۰");
        var free = await AddShipping("Free", "0");
        var carrier = (await Shipping(s => s.SaveAsync(
            null, new ShippingMethodInput { Name = "Bus", PriceToman = "x", IsPaidToCarrier = true, IsActive = false }, Ct))).Value;

        async Task<ShippingMethodItem[]> List() => [.. (await Shipping(s => s.ListAsync(Ct))).Value];
        (await List()).ShouldBe(
        [
            new(post, "Post", 45_000, null, false, true),
            new(free, "Free", 0, null, false, true),
            new(carrier, "Bus", 0, null, true, false),
        ]);

        await Shipping(s => s.PlaceAsync(carrier, 1, Ct));
        (await List()).Select(m => m.Name).ShouldBe(["Post", "Bus", "Free"]);
        (await Shipping(s => s.GetAsync(post, Ct))).Value.PriceToman.ShouldBe("45000");
        (await Shipping(s => s.DeleteAsync(free, Ct))).IsSuccess.ShouldBeTrue();
        (await List()).Select(m => m.Name).ShouldBe(["Post", "Bus"]);

        foreach (var price in new[] { null, "", "-1", "1.5", "1000000001", "x" })
        {
            var error = (await Shipping(s => s.SaveAsync(null, new ShippingMethodInput { Name = "a", PriceToman = price }, Ct))).Error;
            error.ShouldNotBeNull().Code.ShouldBe("shop.shipping.price_invalid", price);
        }

        (await Shipping(s => s.SaveAsync(null, new ShippingMethodInput { PriceToman = "1" }, Ct))).Error!.Code
            .ShouldBe("shop.catalog.name_required");
    }

    [Fact]
    public async Task ShippingOfAnotherTenant_IsNotFound()
    {
        var id = await AddShipping("Post");
        var other = Guid.CreateVersion7();

        (await Shipping(s => s.GetAsync(id, Ct), other)).Error!.Code.ShouldBe("shop.shipping.not_found");
        (await Shipping(s => s.SaveAsync(id, new ShippingMethodInput { Name = "x", PriceToman = "1" }, Ct), other)).Error!.Code
            .ShouldBe("shop.shipping.not_found");
        (await Shipping(s => s.PlaceAsync(id, 0, Ct), other)).Error!.Code.ShouldBe("shop.shipping.not_found");
        (await Shipping(s => s.DeleteAsync(id, Ct), other)).Error!.Code.ShouldBe("shop.shipping.not_found");
        (await Shipping(s => s.ListAsync(Ct), other)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Everything_IsForTheOwnerOnly()
    {
        var id = await AddShipping("Post");
        database.Host.User.Role = Roles.TenantEditor;

        var results = new[]
        {
            await Run<ShopSettingsService, Result>(async s => await s.GetAsync(Ct)),
            await Run<ShopSettingsService, Result>(async s => await s.SaveAsync(new ShopSettingsInput(), Ct)),
            await Shipping<Result>(async s => await s.ListAsync(Ct)),
            await Shipping<Result>(async s => await s.GetAsync(id, Ct)),
            await Shipping<Result>(async s => await s.SaveAsync(null, new ShippingMethodInput(), Ct)),
            await Shipping(s => s.PlaceAsync(id, 0, Ct)),
            await Shipping(s => s.DeleteAsync(id, Ct)),
        };

        results.ShouldAllBe(r => r.Error != null && r.Error.Code == "identity.access.denied");
    }

    [Fact]
    public async Task Pages_ExistForTheOwnerOfAShopOnly()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var shop = await cms.CreateTenant(vertical: Vertical.FabricShop);
        await cms.CreateUser("09121110151", Roles.TenantOwner, tenantId: shop);
        await cms.CreateUser("09121110152", Roles.TenantEditor, tenantId: shop);
        await cms.CreateUser("09121110153", Roles.TenantOwner);
        var (owner, editor, baker) = (cms.Client(), cms.Client(), cms.Client());
        await SignIn(owner, "09121110151");
        await SignIn(editor, "09121110152");
        await SignIn(baker, "09121110153");

        foreach (var page in new[] { "/shop/settings", "/shop/shipping", "/shop/shipping/new" })
        {
            (await owner.GetAsync(page, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, page);
            (await editor.GetAsync(page, Ct)).StatusCode.ShouldNotBe(HttpStatusCode.OK, page);
            (await baker.GetAsync(page, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound, page);
        }

        foreach (var client in new[] { owner, editor })
        {
            (await client.GetAsync("/shop/orders", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await client.GetAsync($"/shop/orders/{Guid.CreateVersion7()}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await baker.GetAsync("/shop/orders", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.GetStringAsync("/", Ct)).ShouldContain("href=\"/shop/settings\"");
        (await editor.GetStringAsync("/", Ct)).ShouldNotContain("href=\"/shop/settings\"");
    }

    private async Task<T> Run<TService, T>(Func<TService, Task<T>> action, Guid? tenant = null)
        where TService : notnull
    {
        await using var session = database.Host.Open(tenant ?? _tenant);
        return await action(session.Services.GetRequiredService<TService>());
    }

    /// <summary>With the name of the tenant and all, as a request has it.</summary>
    private async Task<T> AsTenant<TService, T>(Func<TService, Task<T>> action)
        where TService : notnull
    {
        await using var session = database.Host.Open();
        session.Services.GetRequiredService<ITenantContextAccessor>()
            .Set(new TenantInfo(_tenant, "parche", "Parche", Vertical.FabricShop, TenantStatus.Active, null));
        return await action(session.Services.GetRequiredService<TService>());
    }

    private Task<T> Shipping<T>(Func<ShippingMethodService, Task<T>> action, Guid? tenant = null) => Run(action, tenant);

    private async Task<ShopSettingsInput> Settings() => (await Run<ShopSettingsService, Result<ShopSettingsInput>>(s => s.GetAsync(Ct))).Value;

    private async Task<Result<ShopSettingsInput>> Save(Action<ShopSettingsInput> change)
    {
        var input = await Settings();
        change(input);
        return await Run<ShopSettingsService, Result<ShopSettingsInput>>(s => s.SaveAsync(input, Ct));
    }

    private Task<Result<Guid>> SaveShipping(Guid? id, string name, string price = "1000", bool isActive = true) =>
        Shipping(s => s.SaveAsync(id, new ShippingMethodInput { Name = name, PriceToman = price, IsActive = isActive }, Ct));

    private async Task<Guid> AddShipping(string name, string price = "1000", bool isActive = true) =>
        (await SaveShipping(null, name, price, isActive)).Value;

    private Task<Result<Guid>> SavePage(Guid? id, string slug, PublishStatus status) =>
        Run<StorePageService, Result<Guid>>(s => s.SaveAsync(
            id, new StorePageInput { Title = slug, Slug = slug, BodyHtml = "<p>x</p>", Status = status }, Ct));
}
