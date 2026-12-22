using System.Net;
using System.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

/// <summary>From the gateway back to the order, and what happens when the buyer does not come back.</summary>
public sealed partial class ShopSiteTests
{
    private FakePaymentGateway Gateway => (FakePaymentGateway)site.App.Services.GetRequiredService<IPaymentGateway>();

    [Fact]
    [Trait("Feature", "F-SHP-07")]
    [Trait("Feature", "F-SHP-08")]
    public async Task Payment_Made_PaysTheOrderWithTheStoredAmount()
    {
        var (order, reference, _) = await PlaceOrder();
        var page = await Html($"{FakePaymentGateway.Path}?reference={reference}");
        page.ShouldContain(order.ReferenceCode);
        page.ShouldContain("۲۳۰٬۰۰۰ تومان");

        var decided = await PostForm(FakePaymentGateway.Path, ("reference", reference), ("outcome", "Succeeded"));
        decided.Headers.Location!.OriginalString.ShouldBe($"{_address}/checkout/return?reference={reference}");
        var back = await Return(reference);

        back.ShouldBe($"/order/{order.AccessToken}");
        var paid = (await Orders()).ShouldHaveSingleItem();
        (paid.Status, paid.PaidAt.HasValue).ShouldBe((OrderStatus.Paid, true));
        var payment = (await Payments()).ShouldHaveSingleItem();
        (payment.Status, payment.AmountRial, payment.RequiresRefund, payment.Gateway).ShouldBe((OrderPaymentStatus.Succeeded, 2_300_000, false, "Fake"));
        payment.BankReference.ShouldNotBeNullOrEmpty();
        payment.VerifiedAt.ShouldNotBeNull();
        var html = await Html($"/order/{order.AccessToken}");
        html.ShouldContain("پرداخت شده");
        html.ShouldNotContain("method=\"post\"");
        (await Audits("Order.Paid")).ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-SHP-08")]
    public async Task Payment_NotMade_LeavesTheOrderOpenForAnotherTry()
    {
        var (order, reference, _) = await PlaceOrder();

        // Nothing in the address counts but the reference.
        (await Location($"/checkout/return?reference={reference}&status=OK&amount=1")).ShouldBe($"/order/{order.AccessToken}?payment=NotPaid");
        (await Orders()).Single().Status.ShouldBe(OrderStatus.PendingPayment);
        var html = await Html($"/order/{order.AccessToken}?payment=NotPaid");
        html.ShouldContain("پرداخت انجام نشد");
        html.ShouldContain("<form");

        var again = await PostForm($"/order/{order.AccessToken}?handler=Pay");
        IsAtGateway(again).ShouldBeTrue();
        var second = Reference(again);
        second.ShouldNotBe(reference);
        Gateway.Decide(second, PaymentOutcome.Succeeded);
        (await Return(second)).ShouldBe($"/order/{order.AccessToken}");
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);

        // Nothing is left to pay, and an old notice is not shown.
        (await PostForm($"/order/{order.AccessToken}?handler=Pay")).Headers.Location!.OriginalString
            .ShouldBe($"/order/{order.AccessToken}?payment=Unavailable");
        (await Html($"/order/{order.AccessToken}?payment=NotPaid")).ShouldNotContain("پرداخت انجام نشد");
    }

    [Fact]
    [Trait("Feature", "F-SHP-08")]
    public async Task Return_ForgedOrOfAnotherTenant_IsNotFound()
    {
        var (_, reference, _) = await PlaceOrder();
        Gateway.Decide(reference, PaymentOutcome.Succeeded);
        var (address, tenant) = (_address, _tenant);
        (_address, _tenant) = await AddTenant(Vertical.Shop);

        foreach (var query in new[] { string.Empty, "?reference=", "?reference=x", $"?reference={reference}", $"?reference={new string('0', 32)}" })
        {
            (await Status($"/checkout/return{query}")).ShouldBe(HttpStatusCode.NotFound, query);
        }

        (_address, _tenant) = (address, tenant);
        (await Orders()).Single().Status.ShouldBe(OrderStatus.PendingPayment);
    }

    [Fact]
    [Trait("Feature", "F-SHP-08")]
    public async Task Return_ManyTimesAtOnce_PaysOnce()
    {
        var (order, reference, _) = await PlaceOrder();
        Gateway.Decide(reference, PaymentOutcome.Succeeded);

        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Return(reference)).Append(Reconciled(reference)));
        await Return(reference);

        answers.ShouldAllBe(a => a == $"/order/{order.AccessToken}");
        (await Payments()).ShouldHaveSingleItem().RequiresRefund.ShouldBeFalse();
        (await Audits("Order.Paid")).ShouldBe(1);
        (await Audits("OrderPayment.RefundDue")).ShouldBe(0);

        async Task<string> Reconciled(string paid)
        {
            await Reconcile();
            return await Return(paid);
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-08")]
    public async Task Payment_WithoutAClearAnswer_WaitsForTheReconciliation()
    {
        var (order, reference, variant) = await PlaceOrder();
        Gateway.Decide(reference, PaymentOutcome.Unknown);
        (await Return(reference)).ShouldBe($"/order/{order.AccessToken}?payment=Waiting");
        var html = await Html($"/order/{order.AccessToken}?payment=Waiting");
        html.ShouldContain("دوباره پرداخت نکنید");
        html.ShouldNotContain("method=\"post\"");

        // However long it takes, the stock is kept and nothing is guessed.
        site.Clock.Advance(TimeSpan.FromHours(3));
        await Reconcile();
        (await Payments()).Single().Status.ShouldBe(OrderPaymentStatus.Pending);
        (await Orders()).Single().Status.ShouldBe(OrderStatus.PendingPayment);
        (await Stock(variant)).ShouldBe(9);

        Gateway.Decide(reference, PaymentOutcome.Succeeded);
        await Reconcile();
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);
        (await Stock(variant)).ShouldBe(9);
    }

    [Fact]
    [Trait("Feature", "F-SHP-08")]
    public async Task Order_NotPaidInTime_ExpiresAndReturnsItsStockOnce()
    {
        var (order, _, variant) = await PlaceOrder();
        site.Clock.Advance(TimeSpan.FromMinutes(29));
        await Reconcile();
        (await Orders()).Single().Status.ShouldBe(OrderStatus.PendingPayment);

        site.Clock.Advance(TimeSpan.FromMinutes(2));
        await Task.WhenAll(Reconcile(), Reconcile(), Reconcile());
        await Reconcile();

        (await Orders()).Single().Status.ShouldBe(OrderStatus.Expired);
        (await Payments()).Single().Status.ShouldBe(OrderPaymentStatus.Failed);
        (await Stock(variant)).ShouldBe(10);
        (await Audits("Order.Expired")).ShouldBe(1);
        var html = await Html($"/order/{order.AccessToken}");
        html.ShouldContain("مهلت پرداخت این سفارش تمام شده است");
        html.ShouldNotContain("method=\"post\"");
        (await PostForm($"/order/{order.AccessToken}?handler=Pay")).Headers.Location!.OriginalString.ShouldStartWith("/order/");
        (await Payments()).Count.ShouldBe(1);
    }

    [Theory]
    [Trait("Feature", "F-SHP-08")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Payment_AfterTheOrderExpired_TakesTheStockAgainOrIsRefunded(bool isInStock)
    {
        var (order, reference, variant) = await PlaceOrder();
        site.Clock.Advance(TimeSpan.FromMinutes(31));
        await Reconcile();
        var left = isInStock ? 10m : 0.5m;
        await Change(db => db.Set<ShopProductVariant>().ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, left), Ct));
        Gateway.Decide(reference, PaymentOutcome.Succeeded);

        (await Return(reference)).ShouldBe($"/order/{order.AccessToken}");

        var payment = (await Payments()).Single();
        (payment.Status, payment.RequiresRefund).ShouldBe((OrderPaymentStatus.Succeeded, !isInStock));
        (await Orders()).Single().Status.ShouldBe(isInStock ? OrderStatus.Paid : OrderStatus.Expired);
        (await Stock(variant)).ShouldBe(isInStock ? 9 : 0.5m);
        (await Html($"/order/{order.AccessToken}")).Contains("باید به شما برگردد", StringComparison.Ordinal).ShouldBe(!isInStock);
    }

    [Fact]
    [Trait("Feature", "F-SHP-08")]
    public async Task SecondPaymentOfAnOrder_IsFlaggedForRefund()
    {
        var (order, first, variant) = await PlaceOrder();
        var second = Reference(await PostForm($"/order/{order.AccessToken}?handler=Pay"));
        Gateway.Decide(first, PaymentOutcome.Succeeded);
        Gateway.Decide(second, PaymentOutcome.Succeeded);

        await Task.WhenAll(Return(first), Return(second));

        var payments = await Payments();
        payments.ShouldAllBe(p => p.Status == OrderPaymentStatus.Succeeded);
        payments.Count(p => p.RequiresRefund).ShouldBe(1);
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);
        (await Stock(variant)).ShouldBe(9);
    }

    [Fact]
    [Trait("Feature", "F-SHP-07")]
    public async Task WithoutAGateway_TheOrderStaysAndThereIsNoFakePage()
    {
        var (order, reference, _) = await PlaceOrder();
        await using var app = WebHosts.Host<PublicHost>(
            site.ConnectionString, configure: builder => builder.UseSetting("Payments:Provider", "None"));
        var client = app.CreateClient(new() { AllowAutoRedirect = false });

        (await client.GetAsync($"{_address}{FakePaymentGateway.Path}?reference={reference}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var pay = new HttpRequestMessage(HttpMethod.Post, $"{_address}/order/{order.AccessToken}?handler=Pay");
        pay.Headers.Add("Origin", _address);
        (await client.SendAsync(pay, Ct)).Headers.Location!.OriginalString.ShouldBe($"/order/{order.AccessToken}?payment=Unavailable");

        // A payment of a gateway that is gone is not decided by the one that is there.
        (await client.GetAsync($"{_address}/checkout/return?reference={reference}", Ct)).Headers.Location!.OriginalString
            .ShouldBe($"/order/{order.AccessToken}?payment=Waiting");
    }

    [Fact]
    [Trait("Feature", "F-SHP-07")]
    public void FakeGateway_InProduction_StopsTheStart()
    {
        using var app = WebHosts.Host<PublicHost>(
            site.ConnectionString, "Production", builder => builder.UseSetting("Payments:Provider", "Fake"));

        Should.Throw<Exception>(() => app.CreateClient()).ToString().ShouldContain("cannot be 'Fake' in Production");
    }

    [Fact]
    [Trait("Feature", "F-SHP-07")]
    public void SandboxOfTheRealGateway_InProduction_StopsTheStart()
    {
        using var app = WebHosts.Host<PublicHost>(
            site.ConnectionString,
            "Production",
            builder => builder.UseSetting("Payments:Provider", "Zarinpal").UseSetting("Payments:Sandbox", "true"));

        Should.Throw<Exception>(() => app.CreateClient()).ToString().ShouldContain("Sandbox cannot be true in Production");
    }

    private static bool IsAtGateway(HttpResponseMessage response) =>
        response.Headers.Location!.OriginalString.Contains(FakePaymentGateway.Path, StringComparison.Ordinal);

    private static string Reference(HttpResponseMessage response) =>
        HttpUtility.ParseQueryString(response.Headers.Location!.Query)["reference"]!;

    /// <summary>One metre of Velvet for 185,000 Toman and the post for 45,000.</summary>
    private async Task<(Order Order, string Reference, Guid Variant)> PlaceOrder()
    {
        var variant = await AddOrderable();
        var cart = $"{variant:N}-1";
        var placed = await SendCheckout(await OpenCheckout(cart), cart);
        IsAtGateway(placed).ShouldBeTrue();
        return ((await Orders()).Single(), Reference(placed), variant);
    }

    private Task<HttpResponseMessage> PostForm(string path, params (string Name, string Value)[] fields)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, _address + path)
        {
            Content = new FormUrlEncodedContent(fields.Select(f => KeyValuePair.Create(f.Name, f.Value))),
        };
        request.Headers.Add("Origin", _address);
        return Send(request, cart: null);
    }

    private async Task<string> Location(string path) => (await Get(path, cart: null)).Headers.Location!.OriginalString;

    private Task<string> Return(string reference) => Location($"/checkout/return?reference={reference}");

    private Task Reconcile() => site.App.Services.GetRequiredService<PaymentReconciliation>().RunAsync(Ct);

    private async Task<List<OrderPayment>> Payments()
    {
        List<OrderPayment> payments = [];
        await Change(async db => payments = await db.Set<OrderPayment>().AsNoTracking().ToListAsync(Ct));
        return payments;
    }

    private async Task<int> Audits(string action)
    {
        var count = 0;
        await Change(async db => count = await db.Set<AuditLog>().CountAsync(l => l.TenantId == _tenant && l.Action == action, Ct));
        return count;
    }
}
