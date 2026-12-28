using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

/// <summary>What buyers say about the products (SHOP.md §13).</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-67")]
    public async Task Review_IsForWhatArrivedOnly()
    {
        var (order, _, _) = await PlacePaidOrder();
        var form = $"/order/{order.AccessToken}/review/1";
        (await Status(form)).ShouldBe(HttpStatusCode.NotFound);
        (await Html($"/order/{order.AccessToken}")).ShouldNotContain("/review/");

        // On its way: a week later it is there, also where nobody notes that.
        await Advance(order.Id, OrderStatus.Preparing);
        await Advance(order.Id, OrderStatus.Shipped);
        (await Status(form)).ShouldBe(HttpStatusCode.NotFound);
        (await PostReview(form, SomeToken(), ("Input.Rating", "5"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        site.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromMinutes(1));
        (await Status(form)).ShouldBe(HttpStatusCode.OK);

        await Advance(order.Id, OrderStatus.Delivered);
        (await Html($"/order/{order.AccessToken}")).ShouldContain($"href=\"{form}\"");
        var response = await Get(form, cart: null);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        response.Headers.GetValues("Referrer-Policy").ShouldBe(["strict-origin"]);
        var html = await response.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("content=\"noindex\"");
        html.ShouldContain("Velvet");
        html.ShouldNotContain(" style=");
        html.ShouldNotContain(order.Mobile);

        string[] closed =
        [
            $"/order/{order.AccessToken}/review/2", $"/order/{order.AccessToken}/review/x",
            $"/order/{new string('x', order.AccessToken.Length)}/review/1", "/order/x/review/1",
        ];
        foreach (var path in closed)
        {
            (await Status(path)).ShouldBe(HttpStatusCode.NotFound, path);
        }

        // Neither in another shop, nor where nobody wants reviews.
        var first = _address;
        _address = (await AddTenant(Vertical.FabricShop)).Address;
        (await Status(form)).ShouldBe(HttpStatusCode.NotFound);
        _address = first;
        await SwitchReviews(false);
        (await Status(form)).ShouldBe(HttpStatusCode.NotFound);
        (await Html($"/order/{order.AccessToken}")).ShouldNotContain("/review/");
    }

    [Fact]
    [Trait("Feature", "F-SHP-67")]
    [Trait("Feature", "F-SHP-68")]
    [Trait("Feature", "F-SHP-69")]
    public async Task Review_IsSeenOnceTheStaffPublishedIt_AndWaitsAgainAfterAChange()
    {
        var order = await DeliverOrder();
        var form = $"/order/{order.AccessToken}/review/1";
        (await WriteReview(order, ("Input.Rating", "4"), ("Input.Text", "Soft <b>and</b> heavy\r\n\r\n\r\n\r\nGood"), ("Input.DisplayName", "Mina <i>")))
            .ShouldBeRedirectTo($"{form}?done=true");
        (await Html($"{form}?done=true")).ShouldContain("ممنون. نظر شما ثبت شد");
        (await Html(form)).ShouldContain("در انتظار بررسی فروشگاه");
        await NotOnTheSite();

        var waiting = (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem();
        waiting.ShouldSatisfyAllConditions(
            r => (r.ProductName, r.OrderCode, r.Rating, r.Name).ShouldBe(("Velvet", order.ReferenceCode, 4, "Mina <i>")),
            r => r.Text.ShouldBe("Soft <b>and</b> heavy\n\nGood"));
        (await Moderate(s => s.ApproveAsync(waiting.Id, waiting.Version, Ct))).Error.ShouldBeNull();

        var html = await Html("/shop/p/velvet");
        html.ShouldContain("Soft &lt;b&gt;and&lt;/b&gt; heavy");
        html.ShouldContain("Mina &lt;i&gt;");
        html.ShouldContain("امتیاز ۴ از ۵");
        html.ShouldNotContain("<b>and</b>");
        html.ShouldNotContain(" style=");
        html.ShouldNotContain(order.Mobile);
        html.ShouldNotContain(order.FullName);
        (await Html("/shop/c/category-of-velvet")).ShouldContain("امتیاز ۴ از ۵، ۱ نظر");
        (await Html($"/order/{order.AccessToken}")).ShouldContain("نظر شما منتشر شده است");

        // The same once more changes nothing; anything else has to be read again.
        await WriteReview(order, ("Input.Rating", "4"), ("Input.Text", "Soft <b>and</b> heavy\n\nGood"), ("Input.DisplayName", "Mina <i>"));
        (await Html("/shop/p/velvet")).ShouldContain("id=\"reviews\"");
        await WriteReview(order, ("Input.Rating", "1"), ("Input.Text", "Changed"));
        await NotOnTheSite();

        var changed = (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem();
        (changed.Id, changed.Name).ShouldBe((waiting.Id, null));
        await Moderate(s => s.ApproveAsync(changed.Id, changed.Version, Ct));
        (await Html("/shop/p/velvet")).ShouldContain("Changed");
        (await PostForm($"{form}?handler=Delete")).ShouldBeRedirectTo($"/order/{order.AccessToken}");
        await NotOnTheSite();
        (await ReviewsWith(ReviewStatus.Pending)).ShouldBeEmpty();
        (await PostForm($"{form}?handler=Delete")).ShouldBeRedirectTo($"/order/{order.AccessToken}");

        async Task NotOnTheSite()
        {
            var page = await Html("/shop/p/velvet");
            page.ShouldNotContain("id=\"reviews\"");
            page.ShouldNotContain("aggregateRating");
            (await Html("/shop/c/category-of-velvet")).ShouldNotContain("card__rating");
            (await Location("/shop/p/velvet/reviews")).ShouldBe("/shop/p/velvet");
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-67")]
    public async Task Review_FormTellsWhatIsWrong()
    {
        var order = await DeliverOrder();
        var form = $"/order/{order.AccessToken}/review/1";
        foreach (var rating in new[] { "", "0", "6", "x", "4.5" })
        {
            (await Refused(("Input.Rating", rating), ("Input.Text", "Kept text"))).ShouldSatisfyAllConditions(
                html => html.ShouldContain("انتخاب کنید چند ستاره می‌دهید"), html => html.ShouldContain("Kept text"));
        }

        (await Refused(("Input.Rating", "5"), ("Input.Text", new string('a', 1001)))).ShouldContain("aria-invalid=\"true\"");
        (await Refused(("Input.Rating", "5"), ("Input.DisplayName", new string('a', 41)))).ShouldContain("aria-invalid=\"true\"");

        // A form of another site, without its token, or that was open for too long.
        var token = await ReviewToken(form);
        (await PostReview(form, token, _address.Replace("site", "evil", StringComparison.Ordinal), ("Input.Rating", "5")))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await PostReview(form, "x", ("Input.Rating", "5"))).StatusCode.ShouldBe(HttpStatusCode.OK);
        site.Clock.Advance(TimeSpan.FromDays(3));
        (await (await PostReview(form, token, ("Input.Rating", "5"), ("Input.Text", "Kept text"))).Content.ReadAsStringAsync(Ct))
            .ShouldSatisfyAllConditions(html => html.ShouldContain("مدت زیادی باز مانده بود"), html => html.ShouldContain("Kept text"));
        (await ReviewsWith(ReviewStatus.Pending)).ShouldBeEmpty();

        // One that nobody can read, on this and on any other page.
        foreach (var path in new[] { form, "/shop/p/velvet/alert", "/cart" })
        {
            (await PostReview(path, "x", ("Input.Text", "\0"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest, path);
        }

        // What turns the text around it, or shows nothing.
        await WriteReview(order, ("Input.Rating", "5"), ("Input.Text", $"a{(char)0x202E}b{(char)0x2066}c{(char)7}"), ("Input.DisplayName", $"{(char)0x200C}"));
        (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            r => r.Text.ShouldBe("abc"), r => r.Name.ShouldBeNull(), r => r.Fit.ShouldBeNull());

        async Task<string> Refused(params (string Name, string Value)[] fields)
        {
            var response = await PostReview(form, await ReviewToken(form), fields);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            return await response.Content.ReadAsStringAsync(Ct);
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-67")]
    public async Task Review_IsOneForAProductAndANumber()
    {
        var order = await DeliverOrder();
        var form = $"/order/{order.AccessToken}/review/1";
        var token = await ReviewToken(form);
        var answers = await Task.WhenAll(Enumerable.Range(1, 4).Select(i => PostReview(form, token, ("Input.Rating", $"{i}"))));
        answers.ShouldAllBe(a => a.StatusCode == HttpStatusCode.Redirect);
        var review = (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem();

        // Whoever orders for the number of somebody else does not get at the review.
        var second = await AddDelivered("velvet", order.Mobile);
        var other = $"/order/{second}/review/1";
        (await Status(other)).ShouldBe(HttpStatusCode.NotFound);
        (await Html($"/order/{second}")).ShouldNotContain("/review/");
        (await PostReview(other, token, ("Input.Rating", "1"), ("Input.Text", "Not mine"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PostForm($"{other}?handler=Delete")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem().Version.ShouldBe(review.Version);

        // Another number may say something else, and an order without a number nothing.
        (await PostReview($"/order/{await AddDelivered("velvet", "09350000001")}/review/1", token, ("Input.Rating", "2"))).StatusCode
            .ShouldBe(HttpStatusCode.Redirect);
        (await Status($"/order/{await AddDelivered("velvet", string.Empty)}/review/1")).ShouldBe(HttpStatusCode.NotFound);
        (await ReviewsWith(ReviewStatus.Pending)).Count.ShouldBe(2);
    }

    [Fact]
    [Trait("Feature", "F-SHP-67")]
    public async Task Review_StartsAtTheProduct_ForWhoIsSignedIn()
    {
        var order = await DeliverOrder();
        (await Html("/shop/p/velvet")).ShouldNotContain("/shop/p/velvet/review");
        (await Status("/shop/p/velvet/review")).ShouldBe(HttpStatusCode.NotFound, "nobody can sign in");
        await EnableLogin();
        (await Html("/shop/p/velvet")).ShouldContain("href=\"/shop/p/velvet/review\"");
        (await Status("/shop/p/none/review")).ShouldBe(HttpStatusCode.NotFound);

        var buyer = NewBuyer();
        (await buyer.Location("/shop/p/velvet/review")).ShouldBe("/account/login?review=velvet");
        (await buyer.Post("/account/login?review=velvet", ("Mobile", order.Mobile))).ShouldBeRedirectTo("/account/code?review=velvet");
        var code = ShownCode(await buyer.Html("/account/code?review=velvet"));
        (await buyer.Post("/account/code?review=velvet", ("code", code))).ShouldBeRedirectTo("/shop/p/velvet/review");
        (await buyer.Location("/shop/p/velvet/review")).ShouldBe($"/order/{order.AccessToken}/review/1");
        (await buyer.Html("/account")).ShouldContain("درباره خریدتان نظر بدهید");

        // Written about already: there, whichever order is the newest.
        await WriteReview(order, ("Input.Rating", "5"));
        await AddDelivered("velvet", order.Mobile);
        (await buyer.Location("/shop/p/velvet/review")).ShouldBe($"/order/{order.AccessToken}/review/1");
        (await buyer.Html("/account")).ShouldNotContain("درباره خریدتان نظر بدهید");

        // The target is a product of this site, whatever somebody writes there.
        (await buyer.Location("/account/login?review=//evil.example")).ShouldBe("/shop/p/%2F%2Fevil.example/review");
        (await (await SignIn("09350000009")).Html("/shop/p/velvet/review")).ShouldContain("سفارش رسیده‌ای با شماره شما پیدا نشد");
    }

    [Fact]
    [Trait("Feature", "F-SHP-67")]
    [Trait("Feature", "F-SHP-68")]
    public async Task Review_AsksAboutTheSizeOfClothesOnly()
    {
        await OpenClothingShop();
        await AddCoat();
        var ready = $"/order/{await AddDelivered("coat", "09350000001", v => v.SizeName == "40")}/review/1";
        (await Html(ready)).ShouldContain("سایزش چطور بود؟");
        await PostReview(ready, await ReviewToken(ready), ("Input.Rating", "4"), ("Input.Fit", "TooSmall"));
        var sewn = $"/order/{await AddDelivered("coat", "09350000002", v => v.SizeName == SizeNames.MadeToMeasure)}/review/1";
        (await Html(sewn)).ShouldNotContain("سایزش چطور بود؟");
        await PostReview(sewn, await ReviewToken(sewn), ("Input.Rating", "5"), ("Input.Fit", "TooSmall"));
        (await ReviewsWith(ReviewStatus.Pending)).ToDictionary(r => r.Rating, r => r.Fit)
            .ShouldBe(new Dictionary<int, ReviewFit?> { [4] = ReviewFit.TooSmall, [5] = null }, ignoreOrder: true);

        foreach (var review in await ReviewsWith(ReviewStatus.Pending))
        {
            await Moderate(s => s.ApproveAsync(review.Id, review.Version, Ct));
        }

        var html = await Html("/shop/p/coat");
        html.ShouldContain("سایزش کوچک‌تر از انتظار بود");
        html.ShouldNotContain("review-fit", customMessage: "one answer is no picture of the size");
        await AddReviews("coat", (5, ReviewFit.RightSize), (5, ReviewFit.RightSize), (4, ReviewFit.RightSize));
        (await Html("/shop/p/coat")).ShouldSatisfyAllConditions(
            page => page.ShouldContain("review-fit"), page => page.ShouldContain("۷۵٪"), page => page.ShouldContain("۲۵٪"));

        // Fabric has no size, whatever a form says.
        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        _kind = null;
        var order = await DeliverOrder();
        (await Html($"/order/{order.AccessToken}/review/1")).ShouldNotContain("سایزش چطور بود؟");
        await WriteReview(order, ("Input.Rating", "5"), ("Input.Fit", "TooSmall"));
        (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem().Fit.ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-SHP-68")]
    public async Task Reviews_AreFoundByStarsAndPage_WithTheirAverage()
    {
        await AddOrderable();
        await AddColour("Linen");
        await AddReviews("velvet", [.. Enumerable.Repeat<(int, ReviewFit?)>((5, null), 9), (4, null), (2, null), (2, null)]);

        // (45 + 4 + 4) / 12 = 4.42
        var html = await Html("/shop/p/velvet");
        html.ShouldContain("امتیاز ۴٫۴ از ۵");
        html.ShouldContain("href=\"/shop/p/velvet/reviews\"");
        Regex.Count(html, "<li class=\"review\">").ShouldBe(ReviewReader.LatestCount);
        var data = Data(html).Single(d => Text(d, "@type") == "Product");
        var rating = data.GetProperty("aggregateRating");
        (rating.GetProperty("ratingValue").GetDecimal(), rating.GetProperty("reviewCount").GetInt32()).ShouldBe((4.4m, 12));
        data.GetProperty("review").EnumerateArray().Select(r => Text(r.GetProperty("author"), "name")).ShouldBe(["Buyer 12", "Buyer 11", "Buyer 10", "Buyer 9"]);
        (await Html("/shop/p/linen")).ShouldNotContain("aggregateRating");

        // The newest first, ten on a page.
        Names(await Html("/shop/p/velvet/reviews")).ShouldBe(Enumerable.Range(3, 10).Reverse().Select(i => Persian($"Buyer {i}")));
        Names(await Html("/shop/p/velvet/reviews?page=2")).ShouldBe([Persian("Buyer 2"), Persian("Buyer 1")]);
        Names(await Html("/shop/p/velvet/reviews?stars=2")).ShouldBe([Persian("Buyer 12"), Persian("Buyer 11")]);
        (await Html("/shop/p/velvet/reviews?stars=3")).ShouldContain("نظری با ۳ ستاره نیست");
        (await Html("/shop/p/velvet/reviews")).ShouldContain("content=\"noindex\"");
        foreach (var path in new[] { "?page=3", "?page=0", "?page=x", "?stars=0", "?stars=6", "?stars=2&page=2", "?page=2147483647" })
        {
            (await Status($"/shop/p/velvet/reviews{path}")).ShouldBe(HttpStatusCode.NotFound, path);
        }

        (await Status("/shop/p/none/reviews")).ShouldBe(HttpStatusCode.NotFound);

        // Off: nowhere, but nothing is lost.
        await SwitchReviews(false);
        (await Html("/shop/p/velvet")).ShouldNotContain("review");
        (await Html("/shop/c/category-of-velvet")).ShouldNotContain("card__rating");
        (await Location("/shop/p/velvet/reviews")).ShouldBe("/shop/p/velvet");
        await SwitchReviews(true);
        (await Html("/shop/p/velvet")).ShouldContain("امتیاز ۴٫۴ از ۵");

        static List<string> Names(string html) =>
            [.. ReviewerName().Matches(html).Select(m => m.Groups["name"].Value)];
    }

    [Fact]
    [Trait("Feature", "F-SHP-68")]
    public async Task Reviews_TakeTheSameNumberOfQueriesForAFewAndForMany()
    {
        await AddOrderable();
        await AddColour("Linen");
        await AddReviews("velvet", (5, null));
        string[] paths = ["/shop/p/velvet", "/shop/p/velvet/reviews", "/shop", "/shop/c/category-of-velvet"];
        var few = new List<int>();
        foreach (var path in paths)
        {
            few.Add(await Queries(path));
        }

        await AddReviews("linen", (4, null));
        await AddReviews("velvet", [.. Enumerable.Repeat<(int, ReviewFit?)>((3, null), 30)]);

        for (var i = 0; i < paths.Length; i++)
        {
            (await Queries(paths[i])).ShouldBe(few[i], paths[i]);
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-68")]
    [Trait("Feature", "F-SHP-69")]
    public async Task Reviews_ReachThePagesThatAreKept()
    {
        await UseCachedShop();
        await EnableOrdering();
        await AddReviews("velvet", ReviewStatus.Pending, (5, null));
        await Settled();
        (await Html("/shop/p/velvet")).ShouldNotContain("id=\"reviews\"");
        (await Status("/shop/p/velvet/reviews")).ShouldBe(HttpStatusCode.Redirect);

        var review = (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem();
        (await Moderate(s => s.ApproveAsync(review.Id, review.Version, Ct))).Error.ShouldBeNull();
        await Eventually(async () => (await Html("/shop/p/velvet")).Contains("id=\"reviews\"", StringComparison.Ordinal)
            && (await Html("/shop/c/curtain")).Contains("card__rating", StringComparison.Ordinal)
            && await Status("/shop/p/velvet/reviews") == HttpStatusCode.OK);

        review = (await ReviewsWith(ReviewStatus.Approved)).ShouldHaveSingleItem();
        await Moderate(s => s.RejectAsync(review.Id, review.Version, ReviewRejectReason.Unrelated, Ct));
        await Eventually(async () => !(await Html("/shop/p/velvet")).Contains("id=\"reviews\"", StringComparison.Ordinal)
            && !(await Html("/shop/c/curtain")).Contains("card__rating", StringComparison.Ordinal)
            && await Status("/shop/p/velvet/reviews") == HttpStatusCode.Redirect);
    }

    [Fact]
    [Trait("Feature", "F-SHP-69")]
    public async Task Staff_RefusesWithAReason_AndAnswers()
    {
        var order = await DeliverOrder();
        await WriteReview(order, ("Input.Rating", "1"), ("Input.Text", "Secret words"));
        var review = (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem();
        (await Moderate(s => s.CountWaitingAsync(Ct))).ShouldBe(1);

        (await Moderate(s => s.RejectAsync(review.Id, review.Version, null, Ct))).Error!.Code.ShouldBe("shop.review.reason_required");
        (await Moderate(s => s.RejectAsync(review.Id, review.Version, (ReviewRejectReason)9, Ct))).Error!.Code.ShouldBe("shop.review.reason_required");
        (await Moderate(s => s.RejectAsync(review.Id, review.Version, ReviewRejectReason.PersonalData, Ct))).Error.ShouldBeNull();
        (await Html($"/order/{order.AccessToken}/review/1")).ShouldContain("شماره یا اطلاعات شخصی دارد");
        (await Html($"/order/{order.AccessToken}")).ShouldContain("نظر شما منتشر نشد");
        (await Moderate(s => s.CountWaitingAsync(Ct))).ShouldBe(0);

        // Nobody publishes a text that nobody has read.
        await WriteReview(order, ("Input.Rating", "2"), ("Input.Text", "Other words"));
        foreach (var decide in new Func<ReviewService, Task<Result>>[]
        {
            s => s.ApproveAsync(review.Id, review.Version, Ct),
            s => s.RejectAsync(review.Id, review.Version, ReviewRejectReason.Offensive, Ct),
            s => s.ReplyAsync(review.Id, review.Version, new() { Text = "x" }, Ct),
            s => s.ApproveAsync(Guid.CreateVersion7(), review.Version, Ct),
        })
        {
            (await Moderate(decide)).Error!.Code.ShouldBe("shop.review.conflict");
        }

        review = (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem();
        (await Moderate(s => s.ReplyAsync(review.Id, review.Version, new() { Text = new string('a', 1001) }, Ct))).IsSuccess.ShouldBeFalse();
        (await Moderate(s => s.ReplyAsync(review.Id, review.Version, new() { Text = "We are <b>sorry</b>" }, Ct))).Error.ShouldBeNull();
        (await Html("/shop/p/velvet")).ShouldNotContain("sorry", customMessage: "an answer publishes nothing");
        review = (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem();
        (await Moderate(s => s.ApproveAsync(review.Id, review.Version, Ct))).Error.ShouldBeNull();
        (await Html("/shop/p/velvet")).ShouldContain("We are &lt;b&gt;sorry&lt;/b&gt;");
        review = (await ReviewsWith(ReviewStatus.Approved)).ShouldHaveSingleItem();
        await Moderate(s => s.ReplyAsync(review.Id, review.Version, new() { Text = " " }, Ct));
        (await Html("/shop/p/velvet")).ShouldNotContain("sorry");

        (await Audits("ProductReview.Approved"), await Audits("ProductReview.Rejected"), await Audits("ProductReview.Replied")).ShouldBe((1, 1, 2));
        await Change(async db => (await db.Set<AuditLog>().Where(l => l.TenantId == _tenant).Select(l => l.DetailsJson).ToListAsync(Ct))
            .ShouldAllBe(d => !d.Contains("words") && !d.Contains("sorry") && !d.Contains(order.Mobile)));
    }

    [Fact]
    [Trait("Feature", "F-SHP-69")]
    public async Task Staff_SeesTheReviewsOfItsOwnShopOnly()
    {
        await AddOrderable();
        await AddReviews("velvet", ReviewStatus.Pending, (5, null));
        var review = (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem();

        var role = CurrentUser.Role;
        try
        {
            CurrentUser.Role = null;
            foreach (var decide in new Func<ReviewService, Task<Result>>[]
            {
                async s => await s.ListAsync(ReviewStatus.Pending, 1, Ct),
                s => s.ApproveAsync(review.Id, review.Version, Ct),
                s => s.RejectAsync(review.Id, review.Version, null, Ct),
                s => s.ReplyAsync(review.Id, review.Version, new() { Text = "x" }, Ct),
            })
            {
                (await Moderate(decide)).Error!.Code.ShouldBe("identity.access.denied");
            }

            (await Moderate(s => s.CountWaitingAsync(Ct))).ShouldBe(0);
        }
        finally
        {
            CurrentUser.Role = role;
        }

        await AsEditor(async () => (await ReviewsWith(ReviewStatus.Pending)).Count.ShouldBe(1));
        var own = _tenant;
        _tenant = (await AddTenant(Vertical.FabricShop)).Id;
        (await ReviewsWith(ReviewStatus.Pending)).ShouldBeEmpty();
        (await Moderate(s => s.ApproveAsync(review.Id, review.Version, Ct))).Error!.Code.ShouldBe("shop.review.conflict");
        _tenant = own;
        (await ReviewsWith(ReviewStatus.Pending)).ShouldHaveSingleItem();
    }

    [Fact]
    [Trait("Feature", "F-SHP-69")]
    public async Task Staff_ReadsTheReviewsPageByPage()
    {
        await AddOrderable();
        await AddReviews("velvet", ReviewStatus.Pending, [.. Enumerable.Repeat<(int, ReviewFit?)>((5, null), ReviewService.PageSize + 1)]);
        await AddReviews("velvet", (4, null), (3, null));

        var first = (await Moderate(s => s.ListAsync(ReviewStatus.Pending, 1, Ct))).Value;
        first.Counts.ShouldBe(
            new Dictionary<ReviewStatus, int> { [ReviewStatus.Pending] = ReviewService.PageSize + 1, [ReviewStatus.Approved] = 2 }, ignoreOrder: true);
        first.Reviews.Count.ShouldBe(ReviewService.PageSize);
        first.Reviews[0].Name.ShouldBe("Buyer 1", "the oldest waits for the longest");
        foreach (var last in new[] { 2, 3, int.MaxValue })
        {
            (await Moderate(s => s.ListAsync(ReviewStatus.Pending, last, Ct))).Value.Reviews
                .ShouldHaveSingleItem().Name.ShouldBe($"Buyer {ReviewService.PageSize + 1}");
        }

        (await ReviewsWith(ReviewStatus.Approved)).Select(r => r.Rating).ShouldBe([3, 4]);
    }

    private Task SwitchReviews(bool isOn) => Change(db => db.Set<ShopSettings>()
        .ExecuteUpdateAsync(s => s.SetProperty(x => x.OffersReviews, isOn), Ct));

    private Task<T> Moderate<T>(Func<ReviewService, Task<T>> action) => Use(action);

    private async Task<IReadOnlyList<ReviewItem>> ReviewsWith(ReviewStatus status) =>
        (await Moderate(s => s.ListAsync(status, 1, Ct))).Value.Reviews;

    /// <summary>One metre of Velvet, bought on the site, that the buyer has.</summary>
    private async Task<Order> DeliverOrder()
    {
        var (order, _, _) = await PlacePaidOrder();
        foreach (var status in new[] { OrderStatus.Preparing, OrderStatus.Shipped, OrderStatus.Delivered })
        {
            await Advance(order.Id, status);
        }

        return order;
    }

    /// <summary>Of a product that exists, without the way through the checkout.</summary>
    /// <returns>The secret in its link.</returns>
    private async Task<string> AddDelivered(string slug, string mobile, Func<ShopProductVariant, bool>? choose = null)
    {
        var token = string.Empty;
        await Change(async db => token = (await AddDelivered(db, slug, mobile, choose)).AccessToken);
        return token;
    }

    private async Task<Order> AddDelivered(
        Orak.Persistence.OrakDbContext db, string slug, string mobile, Func<ShopProductVariant, bool>? choose = null)
    {
        var product = await db.Set<ShopProduct>().Include(p => p.Variants).SingleAsync(p => p.Slug == slug, Ct);
        var variant = product.Variants.First(choose ?? (_ => true));
        var secret = Guid.CreateVersion7().ToString("N");
        var order = Order.Place(
            Guid.CreateVersion7(),
            $"SH-{secret[^12..]}",
            secret,
            new OrderRecipient("Sara Karimi", mobile, "b", "c", "d", "1234567890", null),
            new ShippingMethodValues("Post", null, 0, IsPaidToCarrier: false, IsActive: true),
            [OrderLine.Of(1, product.Id, variant.Id, product.Name, variant.ColorName, variant.SizeName, product.SaleUnit, 1_850_000, 1, 1_850_000)],
            site.Clock.GetUtcNow(),
            ipHash: null,
            buyerId: null);
        db.Add(order);
        db.Entry(order).Property(o => o.Status).CurrentValue = OrderStatus.Delivered;
        await db.SaveChangesAsync(Ct);
        return order;
    }

    private Task AddReviews(string slug, params (int Rating, ReviewFit? Fit)[] reviews) => AddReviews(slug, ReviewStatus.Approved, reviews);

    /// <summary>Of buyers with the names "Buyer 1", "Buyer 2" and so on; the last one is the newest.</summary>
    private Task AddReviews(string slug, ReviewStatus status, params (int Rating, ReviewFit? Fit)[] reviews) => Change(async db =>
    {
        var known = await db.Set<ProductReview>().CountAsync(Ct);
        for (var i = 1; i <= reviews.Length; i++)
        {
            var mobile = $"0936{known + i:0000000}";
            var line = (await AddDelivered(db, slug, mobile)).Lines.Single();
            var review = new ProductReview(line.Id, line.ProductId, mobile);
            review.TryWrite(reviews[i - 1].Rating, "Text", $"Buyer {i}", reviews[i - 1].Fit, site.Clock.GetUtcNow().AddMinutes(known + i)).ShouldBeTrue();
            if (status == ReviewStatus.Approved)
            {
                review.Approve();
            }

            db.Add(review);
        }

        await db.SaveChangesAsync(Ct);
    });

    private async Task<string> ReviewToken(string form) =>
        Regex.Match(await Html(form), "name=\"token\" value=\"([^\"]+)\"").Groups[1].Value;

    /// <summary>A true one, for a form that is not there.</summary>
    private string SomeToken()
    {
        using var scope = site.App.Services.CreateScope();
        using var _ = Enter(scope.ServiceProvider);
        return scope.ServiceProvider.GetRequiredService<FormTokens>().Create(FormTokens.Review);
    }

    private async Task<HttpResponseMessage> WriteReview(Order order, params (string Name, string Value)[] fields)
    {
        var form = $"/order/{order.AccessToken}/review/1";
        return await PostReview(form, await ReviewToken(form), fields);
    }

    private Task<HttpResponseMessage> PostReview(string form, string token, params (string Name, string Value)[] fields) =>
        PostReview(form, token, _address, fields);

    private Task<HttpResponseMessage> PostReview(string form, string token, string origin, params (string Name, string Value)[] fields)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, _address + form)
        {
            Content = new FormUrlEncodedContent([new("token", token), .. fields.Select(f => KeyValuePair.Create(f.Name, f.Value))]),
        };
        request.Headers.Add("Origin", origin);
        return Send(request, cart: null);
    }

    [GeneratedRegex("<bdi>(?<name>Buyer \\d+)</bdi>")]
    private static partial Regex ReviewerName();
}
