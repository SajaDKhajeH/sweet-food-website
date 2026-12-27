using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Reports;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>Paying with SnappPay or Digipay next to the card (ADR-0028, SHOP.md §4).</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-64")]
    public async Task PaymentMethod_IsAskedForOnlyWhenThereIsAChoice()
    {
        var cart = $"{await AddOrderable():N}-1";
        (await OpenCheckout(cart)).Html.ShouldNotContain("name=\"PaymentMethod\"");

        await Offer(OnlinePaymentMethod.Digipay);
        var html = (await OpenCheckout(cart)).Html;
        html.ShouldContain("value=\"Card\" checked");
        html.ShouldContain("value=\"Digipay\"");
        html.ShouldNotContain("value=\"SnappPay\"");

        // Codes alone offer nothing.
        await Offer(OnlinePaymentMethod.SnappPay, isOffered: false);
        (await OpenCheckout(cart)).Html.ShouldNotContain("value=\"SnappPay\"");
        await Offer(OnlinePaymentMethod.SnappPay);
        (await OpenCheckout(cart)).Html.ShouldContain("value=\"SnappPay\"");

        // What was chosen stays chosen when the form comes back.
        var again = await SendCheckout(await OpenCheckout(cart), cart, ("Input.FullName", string.Empty), ("PaymentMethod", "SnappPay"));
        (await again.Content.ReadAsStringAsync(Ct)).ShouldContain("value=\"SnappPay\" checked");
    }

    [Theory]
    [Trait("Feature", "F-SHP-65")]
    [Trait("Feature", "F-SHP-66")]
    [InlineData(OnlinePaymentMethod.SnappPay)]
    [InlineData(OnlinePaymentMethod.Digipay)]
    public async Task Instalments_PayTheOrder_AndTheGatewayKnowsTheGoods(OnlinePaymentMethod method)
    {
        var (order, reference) = await PlaceWith(method);
        (await Html($"{FakePaymentGateway.Path}?reference={reference}")).ShouldContain("۲۳۰٬۰۰۰ تومان");
        var purchase = GatewayOf(method).Find(reference)!.Purchase.ShouldNotBeNull();
        purchase.Mobile.ShouldBe("09121234567");
        purchase.Attempt.ShouldStartWith(order.ReferenceCode.Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant());
        purchase.Attempt.ShouldMatch("^[a-z0-9]{11,}$");
        (purchase.GoodsRial + purchase.ShippingRial - purchase.DiscountRial).ShouldBe(order.TotalRial);
        Gateway.Find(reference).ShouldBeNull();

        // With a form from the site of the gateway, as both of them do it.
        GatewayOf(method).Decide(reference, PaymentOutcome.Succeeded);
        (await PostReturn(reference)).ShouldBe($"/order/{order.AccessToken}");

        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);
        var payment = (await Payments()).ShouldHaveSingleItem();
        (payment.Gateway, payment.Status, payment.AmountRial).ShouldBe(($"Fake{method}", OrderPaymentStatus.Succeeded, 2_300_000));
        (await Payments(ReportRange.Of(ReportPeriod.Today, Today))).Value.Methods.ShouldBe([new(null, method, 1, 230_000)]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-64")]
    public async Task PaymentMethod_NotOffered_StartsNothingAndTheOrderStays()
    {
        var cart = $"{await AddOrderable():N}-1";
        var placed = await SendCheckout(await OpenCheckout(cart), cart, ("PaymentMethod", "SnappPay"));
        var order = (await Orders()).Single();
        placed.Headers.Location!.OriginalString.ShouldBe($"/order/{order.AccessToken}?payment=Unavailable");
        foreach (var wrong in new[] { "SnappPay", "Digipay" })
        {
            (await PostForm($"/order/{order.AccessToken}?handler=Pay", ("PaymentMethod", wrong))).Headers.Location!.OriginalString
                .ShouldBe($"/order/{order.AccessToken}?payment=Unavailable", wrong);
        }

        (await Payments()).ShouldBeEmpty();

        // The page of the order offers what there is.
        await Offer(OnlinePaymentMethod.SnappPay);
        (await Html($"/order/{order.AccessToken}?payment=Unavailable")).ShouldContain("value=\"SnappPay\"");
        var paying = await PostForm($"/order/{order.AccessToken}?handler=Pay", ("PaymentMethod", "SnappPay"));
        IsAtGateway(paying).ShouldBeTrue();
        GatewayOf(OnlinePaymentMethod.SnappPay).Find(Reference(paying)).ShouldNotBeNull();
        IsAtGateway(await PostForm($"/order/{order.AccessToken}?handler=Pay")).ShouldBeTrue("the card needs no choice");
    }

    [Fact]
    [Trait("Feature", "F-SHP-64")]
    public async Task ReturnWithTheReferenceInThePath_ProvesNothing()
    {
        var (order, reference) = await PlaceWith(OnlinePaymentMethod.SnappPay);

        (await Location($"/checkout/return/{reference}?state=OK")).ShouldBe($"/order/{order.AccessToken}?payment=NotPaid");
        (await PostReturn(reference)).ShouldBe($"/order/{order.AccessToken}?payment=NotPaid");
        (await Orders()).Single().Status.ShouldBe(OrderStatus.PendingPayment);

        var mine = _address;
        (_address, _) = await AddTenant(Vertical.FabricShop);
        (await Status($"/checkout/return/{reference}")).ShouldBe(HttpStatusCode.NotFound);
        _address = mine;
        (await Status("/checkout/return/none")).ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-SHP-66")]
    public async Task Delivery_IsToldToDigipay_UntilItIsAccepted()
    {
        var digipay = GatewayOf(OnlinePaymentMethod.Digipay);
        var (order, reference) = await PlaceWith(OnlinePaymentMethod.Digipay);
        digipay.Decide(reference, PaymentOutcome.Succeeded);
        await PostReturn(reference);
        (await PaymentOf(order)).AwaitsDelivery.ShouldBeTrue();
        await Advance(order.Id, OrderStatus.Preparing);
        await Advance(order.Id, OrderStatus.Shipped, "123456");
        await Reconcile();
        Told().ShouldBeEmpty();

        await Advance(order.Id, OrderStatus.Delivered);
        digipay.AcceptsDeliveries = false;
        try
        {
            await Reconcile();
            Told().Length.ShouldBe(1);
            (await PaymentOf(order)).AwaitsDelivery.ShouldBeTrue();
            await Reconcile();
            Told().Length.ShouldBe(1, "not every minute");
        }
        finally
        {
            digipay.AcceptsDeliveries = true;
        }

        site.Clock.Advance(TimeSpan.FromMinutes(61));
        await Reconcile();
        await Reconcile();
        var told = Told();
        told.Length.ShouldBe(2);
        told[1].Products.ShouldHaveSingleItem().ShouldBe(digipay.Find(reference)!.Purchase!.Items.Single().Id);
        var payment = await PaymentOf(order);
        (payment.AwaitsDelivery, payment.DeliveryReportedAt.HasValue).ShouldBe((false, true));

        DeliveryReport[] Told() => [.. digipay.Deliveries.Where(d => d.OrderCode == order.ReferenceCode)];
    }

    [Fact]
    [Trait("Feature", "F-SHP-65")]
    public async Task Delivery_OfOtherPayments_IsNobodysBusiness()
    {
        var (order, reference) = await PlaceWith(OnlinePaymentMethod.SnappPay);
        GatewayOf(OnlinePaymentMethod.SnappPay).Decide(reference, PaymentOutcome.Succeeded);
        await PostReturn(reference);
        await Advance(order.Id, OrderStatus.Preparing);
        await Advance(order.Id, OrderStatus.Shipped, "123456");
        await Advance(order.Id, OrderStatus.Delivered);

        (await Payments()).Single().DeliveryReportAt.ShouldBeNull();
        (await PaymentOf(order)).AwaitsDelivery.ShouldBeFalse();

        // The form of a return has to say that the money goes back through them.
        (await Returns(s => s.StartAsync(order.Id, Ct))).Value.Gateways.ShouldBe([(await PaymentOf(order)).Gateway]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-64")]
    public async Task Instalments_ForAMethodThatIsSwitchedOffLater_StillFinish()
    {
        var (order, reference) = await PlaceWith(OnlinePaymentMethod.SnappPay);
        GatewayOf(OnlinePaymentMethod.SnappPay).Decide(reference, PaymentOutcome.Succeeded);
        await Offer(OnlinePaymentMethod.SnappPay, isOffered: false);

        (await PostReturn(reference)).ShouldBe($"/order/{order.AccessToken}");

        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);
    }

    /// <summary>As the owner does it in the settings.</summary>
    private Task Offer(OnlinePaymentMethod method, bool isOffered = true) => Change(async db =>
    {
        var settings = await db.Set<ShopSettings>().SingleAsync(Ct);
        settings.SetGatewayCredentials(
            GatewayCredentials.For(site.App.Services.GetRequiredService<IDataProtectionProvider>(), _tenant, method)
                .Protect(new InstallmentCredentials("a", "b", "c", "d").Write()),
            method);
        var offers = method == OnlinePaymentMethod.SnappPay ? nameof(ShopSettings.OffersSnappPay) : nameof(ShopSettings.OffersDigipay);
        db.Entry(settings).Property(offers).CurrentValue = isOffered;
        await db.SaveChangesAsync(Ct);
    });

    private async Task<(Order Order, string Reference)> PlaceWith(OnlinePaymentMethod method)
    {
        var cart = $"{await AddOrderable():N}-1";
        await Offer(method);
        var placed = await SendCheckout(await OpenCheckout(cart), cart, ("PaymentMethod", $"{method}"));
        IsAtGateway(placed).ShouldBeTrue();
        return ((await Orders()).Single(), Reference(placed));
    }

    private async Task<OrderFilePayment> PaymentOf(Order order) => (await Handle(s => s.GetAsync(order.Id, Ct))).Value.Payments.Single();

    /// <summary>The form of another site, without anything of ours but the address.</summary>
    private async Task<string> PostReturn(string reference)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_address}/checkout/return/{reference}")
        {
            Content = new FormUrlEncodedContent([new("state", "OK"), new("transactionId", reference), new("amount", "1")]),
        };
        request.Headers.Add("Origin", "https://payment.example.ir");
        return (await Send(request, cart: null)).Headers.Location!.OriginalString;
    }
}
