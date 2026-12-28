using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>Products a visitor keeps, with and without an account (FAVORITES-PRODUCT-PLAN.md).</summary>
public sealed partial class ShopSiteTests
{
    private const string FavoritesCookie = "orak.favorites";
    private const string FavoritesCount = "orak.favorites-count";

    [Theory]
    [Trait("Feature", "F-SHP-80")]
    [Trait("Feature", "F-SHP-81")]
    [InlineData(Vertical.FabricShop)]
    [InlineData(Vertical.GeneralShop)]
    [InlineData(Vertical.ClothingShop)]
    public async Task Favorites_OfAGuest_InACatalogueToo(Vertical kind)
    {
        (_address, _tenant) = await AddTenant(kind);
        var (linen, velvet) = await AddTwoProducts();
        var guest = NewBuyer();
        var list = await guest.Html("/shop");
        Hearts(list).ShouldBe([velvet, linen], ignoreOrder: true);
        list.ShouldContain("action=\"/favorites?handler=Add\"");
        Hearts(await guest.Html("/shop/p/linen"))[0].ShouldBe(linen);
        (await guest.Html("/favorites")).ShouldContain("هنوز محصولی");

        // Without a script: the form leads to the list.
        (await Press(guest, "Add", linen)).ShouldBeRedirectTo("/favorites?added=true");
        (await Press(guest, "Add", velvet)).ShouldBeRedirectTo("/favorites?added=true");
        (await Press(guest, "Add", linen)).ShouldBeRedirectTo("/favorites?added=true");

        var response = await guest.Get("/favorites?added=true");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var html = await response.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("content=\"noindex\"");
        html.ShouldContain("اضافه شد");
        html.ShouldContain("فقط در همین مرورگر");
        html.ShouldNotContain("/account/login", customMessage: "a catalogue has no accounts");
        Hearts(html).ShouldBe([velvet, linen]);
        Regex.Count(html, "aria-pressed=\"true\"").ShouldBe(2);
        guest.Cookies[FavoritesCount].ShouldBe("2");

        (await Press(guest, "Remove", velvet)).ShouldBeRedirectTo("/favorites");
        Hearts(await guest.Html("/favorites")).ShouldBe([linen]);
        await Press(guest, "Remove", linen);
        await guest.Html("/favorites");
        guest.Cookies.ShouldNotContainKey(FavoritesCookie);
        guest.Cookies.ShouldNotContainKey(FavoritesCount);
        await Change(async db => (await db.Set<BuyerFavorite>().CountAsync(Ct)).ShouldBe(0));
    }

    [Fact]
    [Trait("Feature", "F-SHP-80")]
    public async Task Favorites_ForTheScript_SayWhatIsKeptAndHowMany()
    {
        var (linen, velvet) = await AddTwoProducts();
        var guest = NewBuyer();

        (await Ask(guest, "Add", linen)).GetProperty("count").GetInt32().ShouldBe(1);
        (await Ask(guest, "Add", velvet)).GetProperty("count").GetInt32().ShouldBe(2);
        (await Ask(guest, "Remove", linen)).GetProperty("count").GetInt32().ShouldBe(1);
        (await Kept(guest)).ShouldBe([velvet]);

        // The list goes to its own pages only and is hidden from scripts; the number is for them.
        var set = (await Press(guest, "Add", linen)).Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(FavoritesCookie + "=", StringComparison.Ordinal));
        set.ShouldContain("path=/favorites;", Case.Insensitive);
        set.ShouldContain("httponly", Case.Insensitive);
        set.ShouldContain("samesite=lax", Case.Insensitive);
        var count = (await guest.Get("/favorites")).Headers.GetValues("Set-Cookie").Single();
        count.ShouldStartWith(FavoritesCount + "=2;");
        count.ShouldNotContain("httponly", Case.Insensitive);
    }

    [Fact]
    [Trait("Feature", "F-SHP-80")]
    [Trait("Feature", "F-SHP-81")]
    public async Task Favorites_OnlyWhatThisShopShows()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Foreign");
        var foreign = await IdOf("foreign");
        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        var (linen, velvet) = await AddTwoProducts();
        await AddProduct(await AddCategory("Other"), "Draft", p => p.Status = PublishStatus.Draft);
        var guest = NewBuyer();
        foreach (var wrong in new[] { foreign, await IdOf("draft"), Guid.CreateVersion7(), Guid.Empty })
        {
            var refused = await Send(guest, "Add", wrong);
            refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await refused.Content.ReadAsStringAsync(Ct)).ShouldNotContain("count");
            (await (await Press(guest, "Add", wrong)).Content.ReadAsStringAsync(Ct)).ShouldContain("دیگر در فروشگاه نیست");
        }

        guest.Cookies.ShouldNotContainKey(FavoritesCookie);

        // What is sold out stays; what the shop hides is told and comes back.
        await Press(guest, "Add", linen);
        await Press(guest, "Add", velvet);
        await SetStatus("linen", PublishStatus.Draft);
        await Change(db => db.Set<ShopProductVariant>().ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, 0), Ct));
        var html = await guest.Html("/favorites");
        Hearts(html).ShouldBe([velvet]);
        html.ShouldContain("ناموجود");
        html.ShouldContain("۱ محصول دیگر");
        (await Kept(guest)).ShouldBe([velvet]);
        guest.Cookies[FavoritesCount].ShouldBe("1");
        await SetStatus("linen", PublishStatus.Published);
        Hearts(await guest.Html("/favorites")).ShouldBe([velvet, linen]);

        // Anybody can write a cookie.
        guest.Cookies[FavoritesCookie] = $"{Coded(foreign)}.<script>.{Coded(linen)}";
        html = await guest.Html("/favorites");
        Hearts(html).ShouldBe([linen]);
        html.ShouldNotContain("Foreign");
    }

    [Fact]
    [Trait("Feature", "F-SHP-80")]
    [Trait("Feature", "F-SHP-82")]
    public async Task Favorites_AreLimited_AndWhatIsHiddenMakesRoom()
    {
        await EnableLogin();
        var (linen, velvet) = await AddTwoProducts();
        await AddProduct(await AddCategory("Hidden"), "Draft", p => p.Status = PublishStatus.Draft);
        var hidden = await IdOf("draft");
        var category = await CategoryOf("linen");
        var many = await AddManyProducts(category, FavoriteList.MaxCount - 1);

        var guest = NewBuyer();
        guest.Cookies[FavoritesCookie] = string.Join('.', many.Append(linen).Select(Coded));
        var refused = await Send(guest, "Add", velvet);
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("problem");
        guest.Cookies[FavoritesCookie] = string.Join('.', many.Append(hidden).Select(Coded));
        (await Ask(guest, "Add", velvet)).GetProperty("count").GetInt32().ShouldBe(FavoriteList.MaxCount);
        (await Kept(guest))[0].ShouldBe(velvet);

        // The same for an account, also when a guest brings more than there is room for.
        var buyer = await SignIn(Mobile);
        buyer.Cookies[FavoritesCookie] = string.Join('.', many.Append(hidden).Select(Coded));
        (await Kept(buyer)).ShouldBe(many);
        (await Ask(buyer, "Add", velvet)).GetProperty("count").GetInt32().ShouldBe(FavoriteList.MaxCount);
        await Change(async db => (await db.Set<BuyerFavorite>().AnyAsync(f => f.ProductId == hidden, Ct)).ShouldBeFalse());
        (await Send(buyer, "Add", linen)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        buyer.Cookies[FavoritesCookie] = Coded(linen);
        (await Kept(buyer)).Count.ShouldBe(FavoriteList.MaxCount);
        buyer.Cookies.ShouldNotContainKey(FavoritesCookie);

        // More than allowed, as many requests at once can make it.
        await Change(async db =>
        {
            var id = await db.Set<Buyer>().Select(b => b.Id).SingleAsync(Ct);
            db.Add(new BuyerFavorite(id, linen, site.Clock.GetUtcNow().AddMinutes(1)));
            await db.SaveChangesAsync(Ct);
        });
        Hearts(await buyer.Html("/favorites")).Count.ShouldBe(FavoriteList.MaxCount);
        (await Kept(buyer))[0].ShouldBe(linen);
    }

    [Fact]
    [Trait("Feature", "F-SHP-82")]
    public async Task Favorites_OfAGuest_GoToTheAccountAndAreThereOnEveryDevice()
    {
        await EnableLogin();
        var (linen, velvet) = await AddTwoProducts();
        var phone = await SignIn(Mobile);
        phone.Cookies[FavoritesCount].ShouldBe("new");
        (await Kept(phone)).ShouldBeEmpty();
        phone.Cookies[FavoritesCount].ShouldBe("0", "another device may add some");
        await Press(phone, "Add", linen);
        phone.Cookies.ShouldNotContainKey(FavoritesCookie);

        // A guest on another device, who signs in later.
        var computer = NewBuyer();
        await Press(computer, "Add", linen);
        await Press(computer, "Add", velvet);
        site.Clock.Advance(TimeSpan.FromSeconds(1));
        await SignIn(computer);
        (await Kept(computer)).ShouldBe([velvet, linen]);
        computer.Cookies.ShouldNotContainKey(FavoritesCookie);
        (await Kept(phone)).ShouldBe([velvet, linen]);
        var html = await phone.Html("/favorites");
        html.ShouldContain(Persian(Mobile));
        html.ShouldNotContain("فقط در همین مرورگر");
        (await phone.Html("/account")).ShouldContain("href=\"/favorites\"");

        // Nobody else gets them, nor can take them away.
        var other = await SignIn("09121110000");
        (await Kept(other)).ShouldBeEmpty();
        await Press(other, "Remove", linen);
        (await Kept(phone)).ShouldBe([velvet, linen]);

        // Nothing stays in the browser.
        (await computer.Post("/account?handler=Logout")).ShouldBeRedirectTo("/");
        computer.Cookies.Keys.ShouldNotContain(k => k.StartsWith(FavoritesCookie, StringComparison.Ordinal));
        (await Kept(computer)).ShouldBeEmpty();
        await Ask(phone, "Remove", velvet);
        (await Kept(phone)).ShouldBe([linen]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-82")]
    public async Task Favorites_OfTheSameNumberInAnotherShop_AreOthers()
    {
        await EnableLogin();
        var (linen, _) = await AddTwoProducts();
        var here = await SignIn(Mobile);
        await Press(here, "Add", linen);
        var (address, tenant) = (_address, _tenant);

        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        await EnableLogin();
        await AddTwoProducts();
        var there = await SignIn(Mobile);
        (await Kept(there)).ShouldBeEmpty();
        (await Send(there, "Add", linen)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await Press(there, "Remove", linen);

        // Brought along in a cookie, it is forgotten.
        there.Cookies[FavoritesCookie] = Coded(linen);
        (await Kept(there)).ShouldBeEmpty();
        await Change(async db => (await db.Set<BuyerFavorite>().CountAsync(Ct)).ShouldBe(0));
        (_address, _tenant) = (address, tenant);
        (await Kept(here)).ShouldBe([linen]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-82")]
    public async Task Favorites_ManyAtOnce_AreKeptOnce()
    {
        await EnableLogin();
        var (linen, velvet) = await AddTwoProducts();
        var buyer = await SignIn(Mobile);
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Tab(buyer)).Select(tab => Send(tab, "Add", linen)));
        answers.ShouldAllBe(a => a.StatusCode == HttpStatusCode.OK);

        // Two pages that open right after the sign-in.
        site.Clock.Advance(TimeSpan.FromSeconds(1));
        var tabs = Enumerable.Range(0, 6).Select(_ => Tab(buyer)).ToList();
        tabs.ForEach(t => t.Cookies[FavoritesCookie] = $"{Coded(velvet)}.{Coded(linen)}");
        await Task.WhenAll(tabs.Select(Kept));
        (await Kept(buyer)).ShouldBe([velvet, linen]);

        // The staff can still delete the product.
        await InTenant(async s => (await s.GetRequiredService<ShopProductService>().DeleteAsync(linen, Ct)).Error is { } error
            ? SharedKernel.Results.Result.Failure<bool>(error)
            : SharedKernel.Results.Result.Success(true));
        (await Kept(buyer)).ShouldBe([velvet]);

        Visitor Tab(Visitor of)
        {
            var tab = NewBuyer();
            foreach (var (name, value) in of.Cookies)
            {
                tab.Cookies[name] = value;
            }

            return tab;
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-80")]
    [Trait("Feature", "F-PUB-04")]
    public async Task Favorites_LeaveNoTraceInKeptPages()
    {
        await UseCachedShop();
        var velvet = await IdOf("velvet");
        var guest = NewBuyer();
        await Press(guest, "Add", velvet);
        await guest.Html("/favorites");
        guest.Cookies[FavoritesCount].ShouldBe("1");

        foreach (var path in new[] { "/", "/shop", "/shop/c/curtain", "/shop/p/velvet" })
        {
            var mine = await guest.Get(path);
            var others = await _client.GetAsync(_address + path, Ct);
            Tag(others).ShouldNotBeNull(path).ShouldBe(Tag(mine), path);
            (await mine.Content.ReadAsStringAsync(Ct)).ShouldNotContain("aria-pressed=\"true\"", customMessage: path);
        }

        Tag(await guest.Get("/favorites")).ShouldBeNull();
        Tag(await guest.Get("/favorites?handler=State")).ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-SHP-80")]
    public async Task Favorites_FormOfAnotherSite_IsRefused()
    {
        var guest = NewBuyer();
        foreach (var handler in new[] { "Add", "Remove" })
        {
            (await guest.Post($"/favorites?handler={handler}", "https://evil.example")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Theory]
    [Trait("Feature", "F-SHP-81")]
    [InlineData(Vertical.Studio)]
    [InlineData(Vertical.Bakery)]
    public async Task Favorites_DoNotExistOnOtherSites(Vertical kind)
    {
        (_address, _tenant) = await AddTenant(kind);
        (await Status("/favorites")).ShouldBe(HttpStatusCode.NotFound);
        (await Status("/favorites?handler=State")).ShouldBe(HttpStatusCode.NotFound);
        (await Html("/")).ShouldNotContain("favorites");
    }

    private async Task<(Guid Linen, Guid Velvet)> AddTwoProducts()
    {
        var category = await AddCategory("Cloth");
        foreach (var name in new[] { "Linen", "Velvet" })
        {
            await AddProduct(category, name, p => (p.SaleUnit, p.QuantityStep) = (SaleUnit.Piece, "1"));
        }

        return (await IdOf("linen"), await IdOf("velvet"));
    }

    private async Task<List<Guid>> AddManyProducts(Guid category, int count)
    {
        var ids = new List<Guid>();
        await Change(async db =>
        {
            var values = await db.Set<ShopProduct>().AsNoTracking().FirstAsync(p => p.CategoryId == category, Ct);
            for (var i = 0; i < count; i++)
            {
                var product = (ShopProduct)Activator.CreateInstance(typeof(ShopProduct), nonPublic: true)!;
                var entry = db.Entry(product);
                foreach (var property in entry.Properties.Where(p => !p.Metadata.IsPrimaryKey() && !p.Metadata.IsConcurrencyToken && p.Metadata.PropertyInfo is not null))
                {
                    property.CurrentValue = property.Metadata.PropertyInfo!.GetValue(values);
                }

                entry.Property(p => p.Slug).CurrentValue = $"many-{i}";
                entry.State = EntityState.Added;
                ids.Add(product.Id);
            }

            await db.SaveChangesAsync(Ct);
        });
        return ids;
    }

    private async Task<Guid> IdOf(string slug)
    {
        var id = Guid.Empty;
        await Change(async db => id = await db.Set<ShopProduct>().Where(p => p.Slug == slug).Select(p => p.Id).SingleAsync(Ct));
        return id;
    }

    private async Task<Guid> CategoryOf(string slug)
    {
        var id = Guid.Empty;
        await Change(async db => id = await db.Set<ShopProduct>().Where(p => p.Slug == slug).Select(p => p.CategoryId).SingleAsync(Ct));
        return id;
    }

    private Task SetStatus(string slug, PublishStatus status) =>
        Change(db => db.Set<ShopProduct>().Where(p => p.Slug == slug).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, status), Ct));

    /// <summary>Signs in a browser that has been used before.</summary>
    private static async Task SignIn(Visitor visitor)
    {
        await visitor.Post("/account/login", ("Mobile", Mobile));
        var code = ShownCode(await visitor.Html("/account/code"));
        (await visitor.Post("/account/code", ("code", code))).ShouldBeRedirectTo("/account");
    }

    private static List<Guid> Hearts(string html) =>
        [.. Regex.Matches(html, "name=\"product\" value=\"([0-9a-f]{32})\"").Select(m => Guid.ParseExact(m.Groups[1].Value, "N"))];

    private static string Coded(Guid product) =>
        Convert.ToBase64String(product.ToByteArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>As without a script.</summary>
    private static Task<HttpResponseMessage> Press(Visitor visitor, string handler, Guid product) =>
        visitor.Post($"/favorites?handler={handler}", ("product", product.ToString("N")));

    /// <summary>As the script does it.</summary>
    private static Task<HttpResponseMessage> Send(Visitor visitor, string handler, Guid product) =>
        visitor.PostForJson($"/favorites?handler={handler}", ("product", product.ToString("N")));

    private static async Task<JsonElement> Ask(Visitor visitor, string handler, Guid product)
    {
        var answer = await Send(visitor, handler, product);
        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await answer.Content.ReadAsStringAsync(Ct)).RootElement;
    }

    private static async Task<List<Guid>> Kept(Visitor visitor)
    {
        var state = JsonDocument.Parse(await visitor.Html("/favorites?handler=State")).RootElement;
        return [.. state.GetProperty("products").EnumerateArray().Select(p => Guid.ParseExact(p.GetString()!, "N"))];
    }
}
