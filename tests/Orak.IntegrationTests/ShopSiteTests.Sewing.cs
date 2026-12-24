using System.Net;
using System.Text.RegularExpressions;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.IntegrationTests;

/// <summary>What the buyer of a garment that is sewn to measure sees of its stages (SHOP.md §12.7).</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-62")]
    public async Task OrderPage_FollowsTheSewing()
    {
        var order = await PlaceSewnOrder();
        var page = $"/order/{order.AccessToken}";
        (await Html(page)).ShouldNotContain("مراحل دوخت");

        await Record(order, SewingStage.Cutting);
        var html = await Html(page);
        html.ShouldContain("پارچه لباس شما در مرحله برش است.");
        WayOn(html).ShouldBe([("برش", true, true), ("دوخت", false, false), ("پرو", false, false), ("آماده تحویل", false, false)]);
        html.ShouldNotContain("gallery.js");

        var photo = await Record(order, SewingStage.Fitting, "<b>Come</b> at 5", withPhoto: true);
        html = await Html(page);
        html.ShouldContain("لباس شما به مرحله پرو رسیده است.");
        html.ShouldContain("&lt;b&gt;Come&lt;/b&gt; at ۵");
        html.ShouldNotContain("<b>Come</b>");
        html.ShouldContain($"{page}/photo/{photo:N}/thumb");
        html.ShouldContain("gallery.js");

        // Nobody has to wait for a stage that was left out.
        WayOn(html).ShouldBe([("برش", true, false), ("پرو", true, true), ("آماده تحویل", false, false)]);

        // On its way only what happened is told.
        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, "1234", Ct))).IsSuccess.ShouldBeTrue();
        html = await Html(page);
        html.ShouldContain("مراحل دوخت");
        html.ShouldNotContain("به مرحله پرو رسیده است");
        WayOn(html).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Feature", "F-SHP-61")]
    public async Task Photo_OpensOnlyWithTheLinkOfItsOrder()
    {
        var order = await PlaceSewnOrder();
        var photo = await Record(order, SewingStage.Cutting, withPhoto: true);
        var address = $"/order/{order.AccessToken}/photo/{photo:N}/thumb";

        var response = await _client.GetAsync(_address + address, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType!.ShouldStartWith("image/");
        response.Headers.CacheControl!.ShouldSatisfyAllConditions(
            c => c.Private.ShouldBeTrue(), c => c.NoCache.ShouldBeTrue(), c => c.Public.ShouldBeFalse());
        response.Headers.GetValues("Cross-Origin-Resource-Policy").ShouldBe(["same-origin"]);
        response.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);

        // Kept by the browser, but asked for each time.
        var again = new HttpRequestMessage(HttpMethod.Get, _address + address);
        again.Headers.IfNoneMatch.Add(response.Headers.ETag!);
        (await _client.SendAsync(again, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotModified);

        var other = await PlaceSewnOrder(isFirst: false);
        await Record(other, SewingStage.Cutting);
        string[] closed =
        [
            $"/media/{photo:N}/thumb",
            $"/order/{other.AccessToken}/photo/{photo:N}/thumb",
            $"/order/{new string('x', order.AccessToken.Length)}/photo/{photo:N}/thumb",
            $"/order/{order.AccessToken}/photo/{Guid.CreateVersion7():N}/thumb",
            $"/order/{order.AccessToken}/photo/{photo:N}/none",
        ];
        foreach (var path in closed)
        {
            (await Status(path)).ShouldBe(HttpStatusCode.NotFound, path);
        }

        // An image of the site has an address of its own.
        var ofTheSite = await AddImage();
        (await Status($"/order/{order.AccessToken}/photo/{ofTheSite:N}/thumb")).ShouldBe(HttpStatusCode.NotFound);

        // Taken away is gone at once, and so is everything of a cancelled order.
        var second = await Record(other, SewingStage.Sewing, withPhoto: true);
        (await Status($"/order/{other.AccessToken}/photo/{second:N}/thumb")).ShouldBe(HttpStatusCode.OK);
        (await Handle(s => s.CancelAsync(other.Id, OrderCancelReason.Other, Ct))).IsSuccess.ShouldBeTrue();
        (await Status($"/order/{other.AccessToken}/photo/{second:N}/thumb")).ShouldBe(HttpStatusCode.NotFound);
        (await Html($"/order/{other.AccessToken}")).ShouldNotContain("مراحل دوخت");

        var step = (await Use<SewingService, IReadOnlyList<SewingGarment>>(async s => (await s.GetAsync(order.Id, Ct)).Value))[0].Steps[0];
        (await Use<SewingService, Orak.SharedKernel.Results.Result>(s => s.UpdateAsync(step.Id, new() { Version = step.Version }, Ct))).Error.ShouldBeNull();
        (await Status(address)).ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-SHP-62")]
    public async Task MyOrders_SayWhereTheGarmentIs()
    {
        var order = await PlaceSewnOrder();
        await Record(order, SewingStage.Sewing);
        await EnableLogin();

        var buyer = await SignIn(order.Mobile);
        (await buyer.Html("/account")).ShouldContain("لباس شما در حال دوخت است.");
    }

    /// <summary>A coat sewn to measure that was bought on the site and paid.</summary>
    private async Task<Order> PlaceSewnOrder(bool isFirst = true)
    {
        if (isFirst)
        {
            await OpenClothingShop();
            await AddCoat();
        }

        var known = (await Orders()).Select(o => o.Id).ToHashSet();
        var sewn = await SizeOf("Red", SizeNames.MadeToMeasure);
        var cart = $"{sewn:N}-1";
        var form = await OpenCheckout(cart);
        IsAtGateway(await SendCheckout(
            form,
            cart,
            ($"Input.Measures[{sewn:N}-{(int)BodyMeasure.Bust}]", "92"),
            ($"Input.Measures[{sewn:N}-{(int)BodyMeasure.Length}]", "110"))).ShouldBeTrue();
        var order = (await Orders()).Single(o => !known.Contains(o.Id));
        var payment = (await Payments()).Single(p => p.OrderId == order.Id);
        Gateway.Decide(payment.GatewayReference!, Orak.Modules.Shop.Payments.PaymentOutcome.Succeeded);
        await Return(payment.GatewayReference!);
        return order;
    }

    /// <returns>The photo, if there is one.</returns>
    private async Task<Guid> Record(Order order, SewingStage stage, string? note = null, bool withPhoto = false)
    {
        var photo = withPhoto
            ? await InTenant(s => ((SewingService)s.GetService(typeof(SewingService))!)
                .UploadPhotoAsync("a.png", new MemoryStream(TestImages.Png(400, 300)), Ct))
            : Guid.Empty;
        (await Use<SewingService, Orak.SharedKernel.Results.Result>(s => s.RecordAsync(
            order.Lines.Single().Id, new() { Stage = stage, Note = note, Photos = withPhoto ? [photo] : [] }, Ct))).Error.ShouldBeNull();
        return photo;
    }

    /// <returns>The stages in the sequence of the page.</returns>
    private static List<(string Name, bool IsReached, bool IsNow)> WayOn(string html) =>
    [
        .. SewingWay().Matches(html).Select(m => (
            m.Groups["name"].Value.Trim(), m.Value.Contains("sewing__reached"), m.Value.Contains("aria-current=\"step\""))),
    ];

    [GeneratedRegex("<li[^>]*>\\s*<span class=\"visually-hidden\">[^<]*</span>(?<name>[^<]*)</li>")]
    private static partial Regex SewingWay();
}
