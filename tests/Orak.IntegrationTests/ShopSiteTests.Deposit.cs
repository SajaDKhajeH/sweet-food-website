using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Reports;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>A surcharge and a deposit for what is sewn to measure (ADR-0026, SHOP.md §12).</summary>
public sealed partial class ShopSiteTests
{
    /// <summary>In Toman: the coat with the surcharge for sewing.</summary>
    private const decimal SewnPrice = 225_000;

    /// <summary>In Toman: 60 percent of it.</summary>
    private const decimal Rest = 135_000;

    /// <summary>In Toman: the rest of the sewn coat, the ready one and the shipping.</summary>
    private const decimal FirstPayment = 320_000;

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Sewn_CostsMore_AlsoWithoutADeposit()
    {
        await OpenSewingShop(depositPercent: null);
        var (sewn, ready) = (await SizeOf("Red", SizeNames.MadeToMeasure), await SizeOf("Red", "38"));

        var html = await Html($"/shop/p/coat?variant={sewn:N}");
        html.ShouldContain("۲۲۵٬۰۰۰ تومان");
        html.ShouldNotContain("بیعانه");
        (await Read("/cart", $"{sewn:N}-1_{ready:N}-1")).ShouldContain("۴۱۰٬۰۰۰ تومان");

        var (order, reference) = await PlaceSewn();
        (order.TotalRial, order.RestRial).ShouldBe((4_550_000, 0));
        order.Lines.Single(l => l.VariantId == sewn).LineTotalRial.ShouldBe(SewnPrice * 10);
        Gateway.Decide(reference, PaymentOutcome.Succeeded);
        await Return(reference);
        (await Payments()).Single().AmountRial.ShouldBe(4_550_000);
        (await Handle(s => s.CountAsync(Ct))).Value.RestDue.ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Deposit_IsPaidFirstAndTheRestLater()
    {
        await OpenSewingShop();
        await SaveSettings();
        await SetOwnerMobile("09120000009");
        var sewn = await SizeOf("Red", SizeNames.MadeToMeasure);
        (await Html($"/shop/p/coat?variant={sewn:N}")).ShouldContain("بیعانه");

        var (order, reference) = await PlaceSewn();
        (order.TotalRial, order.RestRial).ShouldBe((4_550_000, Rest * 10));

        // Nothing is owed until the deposit is there.
        (await Html($"{FakePaymentGateway.Path}?reference={reference}")).ShouldContain("۳۲۰٬۰۰۰ تومان");
        (await Handle(s => s.CountAsync(Ct))).Value.RestDue.ShouldBe(0);
        Gateway.Decide(reference, PaymentOutcome.Succeeded);
        await Return(reference);

        var paid = (await Orders()).Single();
        (paid.Status, paid.RestRial).ShouldBe((OrderStatus.Paid, Rest * 10));
        var page = await Html($"/order/{order.AccessToken}");
        page.ShouldContain("۱۳۵٬۰۰۰ تومان");
        page.ShouldContain($"/order/{order.AccessToken}?handler=Pay");
        (await Handle(s => s.CountAsync(Ct))).Value.RestDue.ShouldBe(1);
        (await Handle(s => s.ListAsync(new(Queue: OrderQueue.RestDue), 1, Ct))).Value.Items.Single().RestToman.ShouldBe(Rest);

        // The buyer turns back once, and pays then.
        var turnedBack = await PayRest(order);
        Gateway.Decide(turnedBack, PaymentOutcome.NotPaid);
        await Return(turnedBack);
        (await Orders()).Single().RestRial.ShouldBe(Rest * 10);
        var second = await PayRest(order);
        (await Html($"{FakePaymentGateway.Path}?reference={second}")).ShouldContain("۱۳۵٬۰۰۰ تومان");
        Gateway.Decide(second, PaymentOutcome.Succeeded);
        await Task.WhenAll(Return(second), Return(second));

        (await Orders()).Single().ShouldSatisfyAllConditions(o => o.RestRial.ShouldBe(0), o => o.Status.ShouldBe(OrderStatus.Paid));
        (await Payments()).Where(p => p.Status == OrderPaymentStatus.Succeeded).Select(p => (p.AmountRial, p.IsRest, p.RequiresRefund))
            .ShouldBe([(FirstPayment * 10, false, false), (Rest * 10, true, false)], ignoreOrder: true);
        (await Audits("Order.RestPaid")).ShouldBe(1);
        var told = (await Queue()).Select(m => m.ToSms()).Single(m => m.Template == OrderMessages.RestPaidTemplate);
        (told.To, told.Code, told.Value).ShouldBe(("09120000009", order.ReferenceCode, "135,000"));
        (await Html($"/order/{order.AccessToken}")).ShouldNotContain("handler=Pay");

        // There is nothing left to pay.
        (await PostForm($"/order/{order.AccessToken}?handler=Pay")).Headers.Location!.OriginalString.ShouldStartWith("/order/");
        (await Payments()).Count.ShouldBe(3);
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Rest_PaidTwice_IsRefundedOnce()
    {
        var order = await PlaceWithDeposit();
        var (first, second) = (await PayRest(order), await PayRest(order));
        Gateway.Decide(first, PaymentOutcome.Succeeded);
        Gateway.Decide(second, PaymentOutcome.Succeeded);

        await Task.WhenAll(Return(first), Return(second));

        (await Orders()).Single().RestRial.ShouldBe(0);
        (await Payments()).Count(p => p is { IsRest: true, RequiresRefund: true }).ShouldBe(1);
        (await Payments()).Count(p => p.RequiresRefund).ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Rest_NotedByTheStaff_CountsOnlyWhileItIsOwed()
    {
        var order = await PlaceWithDeposit();
        Task<Result> Record(decimal amount, ManualPaymentMethod? method = ManualPaymentMethod.Cash) =>
            Manual(s => s.RecordRestAsync(order.Id, amount, method, null, Ct));

        (await Record(Rest, method: null)).Error!.Details![OrderService.ErrorField].ShouldBe(nameof(ManualOrderInput.PaymentMethod));
        (await Record(Rest - 1)).Error!.Code.ShouldBe("shop.order.rest_changed");
        var started = await PayRest(order);
        (await Task.WhenAll(Record(Rest), Record(Rest))).Count(r => r.IsSuccess).ShouldBe(1);
        (await Record(0)).IsSuccess.ShouldBeFalse();

        var file = (await Handle(s => s.GetAsync(order.Id, Ct))).Value;
        (file.Details.RestToman, file.Details.OwesRest, file.RefundableToman).ShouldBe((0, false, FirstPayment + Rest));
        file.History.Count(e => e.Kind == OrderEventKind.RestPaid).ShouldBe(1);

        // Who was at the bank at the same time gets it back.
        Gateway.Decide(started, PaymentOutcome.Succeeded);
        await Return(started);
        (await Payments()).Single(p => p.RequiresRefund).AmountRial.ShouldBe(Rest * 10);

        var tenant = _tenant;
        (_, _tenant) = await AddTenant(Vertical.ClothingShop);
        (await Record(Rest)).IsSuccess.ShouldBeFalse();
        (await Handle(s => s.AskForRestAsync(order.Id, Ct))).IsSuccess.ShouldBeFalse();
        _tenant = tenant;
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Rest_IsAskedForOnceAnHour_AndHoldsUpTheParcel()
    {
        var order = await PlaceWithDeposit();
        async Task<int> Asked() => (await Queue()).Count(m => m.ToSms().Template == OrderMessages.RestTemplate);

        var answers = await Task.WhenAll(Handle(s => s.AskForRestAsync(order.Id, Ct)), Handle(s => s.AskForRestAsync(order.Id, Ct)));
        answers.Count(a => a.IsSuccess).ShouldBe(1);
        answers.Single(a => !a.IsSuccess).Error!.Code.ShouldBe("shop.order.rest_asked_just_now");
        (await Asked()).ShouldBe(1);
        var message = (await Queue()).Select(m => m.ToSms()).Single(m => m.Template == OrderMessages.RestTemplate);
        (message.To, message.Value).ShouldBe(("09121234567", $"https://{new Uri(_address).Host}/order/{order.AccessToken}"));
        site.Clock.Advance(TimeSpan.FromMinutes(61));
        (await Handle(s => s.AskForRestAsync(order.Id, Ct))).IsSuccess.ShouldBeTrue();
        (await Asked()).ShouldBe(2);

        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Preparing, null, Ct))).IsSuccess.ShouldBeTrue();
        (await Handle(s => s.ListToShipAsync(Ct))).Value.ShouldBeEmpty();
        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, "TR-1", Ct))).Error!.Code.ShouldBe("shop.order.rest_unpaid");
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Preparing);
        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, "TR-1", Ct, owesRest: true))).IsSuccess.ShouldBeTrue();

        // It can still be paid when the parcel is there.
        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Delivered, null, Ct))).IsSuccess.ShouldBeTrue();
        (await Handle(s => s.CountAsync(Ct))).Value.RestDue.ShouldBe(1);
        var reference = await PayRest(order);
        Gateway.Decide(reference, PaymentOutcome.Succeeded);
        await Return(reference);
        (await Orders()).Single().RestRial.ShouldBe(0);
        (await Handle(s => s.AskForRestAsync(order.Id, Ct))).Error!.Code.ShouldBe("shop.order.rest_changed");
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Cancel_KeepsWhatTheOwnerSays_AndTheReportsKnowIt()
    {
        NextNoon();
        var order = await PlaceWithDeposit();
        Task<Result> Cancel(string? amount) => Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct, amount));
        foreach (var wrong in new[] { "", "x", "-1", "1.5", "320001" })
        {
            (await Cancel(wrong)).Error!.Details![OrderService.ErrorField].ShouldBe(nameof(OrderFile.RefundableToman), wrong);
        }

        var started = await PayRest(order);
        (await Cancel("۲۳۰۰۰۰")).IsSuccess.ShouldBeTrue();

        var cancelled = (await Orders()).Single();
        (cancelled.Status, cancelled.KeptRial).ShouldBe((OrderStatus.Cancelled, 900_000));
        (await Payments()).Single(p => p.RequiresRefund).ShouldSatisfyAllConditions(
            p => p.AmountRial.ShouldBe(FirstPayment * 10), p => p.RefundAmountRial.ShouldBe(2_300_000));
        (await Handle(s => s.CountAsync(Ct))).Value.RestDue.ShouldBe(0);
        (await Html($"/order/{order.AccessToken}")).ShouldContain("۹۰٬۰۰۰ تومان");

        // What was sold and what went back differ by what the shop kept.
        var sales = (await Sales(OnlyToday)).Value;
        (sales.Figures.SalesToman + sales.Figures.ShippingToman - sales.Figures.ReturnedToman).ShouldBe(90_000);

        // Who pays the rest all the same gets it back.
        Gateway.Decide(started, PaymentOutcome.Succeeded);
        await Return(started);
        (await Payments()).Single(p => p.IsRest).RequiresRefund.ShouldBeTrue();
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Cancel_AfterBothPayments_GivesTheLastOneBackFirst()
    {
        var order = await PlaceWithDeposit();
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        (await Manual(s => s.RecordRestAsync(order.Id, Rest, ManualPaymentMethod.CardToCard, "12", Ct))).IsSuccess.ShouldBeTrue();

        (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct, "200000"))).IsSuccess.ShouldBeTrue();

        (await Payments()).Select(p => (p.IsRest, p.RequiresRefund, p.RefundAmountRial))
            .ShouldBe([(true, true, null), (false, true, 650_000)], ignoreOrder: true);
        (await Orders()).Single().KeptRial.ShouldBe(2_550_000);
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Cancel_WithoutAnythingSewn_GivesEverythingBack()
    {
        await OpenSewingShop();
        var ready = await SizeOf("Red", "38");
        var cart = $"{ready:N}-1";
        var reference = Reference(await SendCheckout(await OpenCheckout(cart), cart));
        Gateway.Decide(reference, PaymentOutcome.Succeeded);
        await Return(reference);
        var order = (await Orders()).Single();
        order.RestRial.ShouldBe(0);

        (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct, "1000"))).IsSuccess.ShouldBeFalse();
        (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct, "230000"))).IsSuccess.ShouldBeTrue();
        (await Orders()).Single().KeptRial.ShouldBe(0);
        (await Payments()).Single().ShouldSatisfyAllConditions(p => p.RequiresRefund.ShouldBeTrue(), p => p.RefundAmountRial.ShouldBeNull());
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Return_MakesTheRestLessBeforeMoneyGoesBack()
    {
        NextNoon();
        var order = await PlaceWithDeposit();
        var started = await PayRest(order);
        var ready = await SizeOf("Red", "38");
        async Task<OrderReturnInput> Form(string amount)
        {
            var input = (await Returns(s => s.StartAsync(order.Id, Ct))).Value.Input;
            input.Reason = OrderReturnReason.Other;
            var line = input.Lines.Single(l => l.LineId == order.Lines.Single(o => o.VariantId == ready).Id);
            (line.Quantity, line.AmountToman) = (amount == "185000" ? "1" : null, amount);
            return input;
        }

        // 185,000 Toman of goods: 135,000 were not paid yet.
        (await Returns(s => s.StartAsync(order.Id, Ct))).Value.ShouldSatisfyAllConditions(
            f => f.LeftToman.ShouldBe(455_000), f => f.RestToman.ShouldBe(Rest));
        (await Returns(async s => await s.CreateAsync(order.Id, await Form("185000"), Ct))).Error.ShouldBeNull();

        (await Orders()).Single().RestRial.ShouldBe(0);
        var back = (await Handle(s => s.GetAsync(order.Id, Ct))).Value.Returns.Single();
        (back.AmountToman, back.RefundToman).ShouldBe((185_000, 50_000));
        var report = (await Payments(OnlyToday)).Value;
        (report.DueToman, report.RestToman, report.ReceivedToman).ShouldBe((50_000, 0, FirstPayment));
        (await Handle(s => s.GetAsync(order.Id, Ct))).Value.RefundableToman.ShouldBe(270_000);

        // The amount at the bank was the old one.
        Gateway.Decide(started, PaymentOutcome.Succeeded);
        await Return(started);
        (await Payments()).Single(p => p.IsRest).RequiresRefund.ShouldBeTrue();
        (await Orders()).Single().RestRial.ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Reports_TellWhatIsOwed()
    {
        NextNoon();
        var order = await PlaceWithDeposit();

        var report = (await Payments(OnlyToday)).Value;

        (report.ReceivedToman, report.RestToman, report.DueToman).ShouldBe((FirstPayment, Rest, 0));
        report.Rests.Single().ShouldSatisfyAllConditions(r => r.OrderId.ShouldBe(order.Id), r => r.Status.ShouldBe(OrderStatus.Paid));

        // The sale is counted once, on the day of the deposit.
        (await Sales(OnlyToday)).Value.Figures.ShouldSatisfyAllConditions(
            f => (f.SalesToman + f.ShippingToman).ShouldBe(455_000), f => f.Orders.ShouldBe(1));
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task ManualOrder_TakesADepositOnlyWhenAsked()
    {
        await OpenSewingShop();
        var sewn = await SizeOf("Red", SizeNames.MadeToMeasure);
        (await Manual(s => s.FindDepositAsync(Ct))).Value.ShouldBe(40);
        var shipping = (await Manual(s => s.ListShippingAsync(Ct))).Value.Single().Id;
        async Task<Order> Place(OrderSource source, bool takesDeposit)
        {
            var line = new ManualOrderLineInput { VariantId = sewn, Quantity = "1" };
            (line.Measures[BodyMeasure.Bust], line.Measures[BodyMeasure.Length]) = ("92", "110");
            var id = (await Manual(s => s.PlaceAsync(
                Guid.CreateVersion7(),
                new()
                {
                    Source = source,
                    Lines = [line],
                    Recipient = new() { FullName = "Sara", Mobile = "09121234567", Province = "Gilan", City = "Rasht", Address = "Street 1", PostalCode = "1234567890" },
                    ShippingMethodId = source == OrderSource.InStore ? null : shipping,
                    TakesDeposit = takesDeposit,
                    IsPaid = true,
                    PaymentMethod = ManualPaymentMethod.Cash,
                },
                Ct))).Value;
            return (await Orders()).Single(o => o.Id == id);
        }

        // Over the counter everything is paid.
        (await Place(OrderSource.InStore, true)).RestRial.ShouldBe(0);
        var order = await Place(OrderSource.Phone, true);
        order.RestRial.ShouldBe(Rest * 10);
        (await Payments()).Single(p => p.OrderId == order.Id).AmountRial.ShouldBe(1_350_000);
        (await SetStock(sewn, 5)).ShouldBe(5);
        (await Place(OrderSource.Phone, false)).RestRial.ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    public async Task Checkout_WhenTheDepositChanges_AsksAgain()
    {
        await OpenSewingShop();
        var (cart, fields) = await SewnCart();
        var form = await OpenCheckout(cart);
        form.Html.ShouldContain("۳۲۰٬۰۰۰ تومان");
        await SetDeposit(80);

        var response = await SendCheckout(form, cart, fields);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Orders()).ShouldBeEmpty();
        IsAtGateway(await SendCheckout(Read(await response.Content.ReadAsStringAsync(Ct)), cart, fields)).ShouldBeTrue();
        (await Orders()).Single().RestRial.ShouldBe(450_000);
    }

    private async Task OpenSewingShop(int? depositPercent = 40)
    {
        await OpenClothingShop();
        await AddCoat();
        await Change(db => db.Set<ShopProduct>().ExecuteUpdateAsync(s => s.SetProperty(p => p.SewingExtraRial, 400_000m), Ct));
        await SetDeposit(depositPercent);
    }

    private Task SetDeposit(int? percent) =>
        Change(db => db.Set<ShopSettings>().ExecuteUpdateAsync(s => s.SetProperty(x => x.DepositPercent, percent), Ct));

    private async Task<decimal> SetStock(Guid variant, decimal stock)
    {
        await Change(db => db.Set<ShopProductVariant>().Where(v => v.Id == variant)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, stock), Ct));
        return await Stock(variant);
    }

    /// <summary>One coat sewn to measure and one ready to wear.</summary>
    private async Task<(string Cart, (string Name, string Value)[] Fields)> SewnCart()
    {
        var (sewn, ready) = (await SizeOf("Red", SizeNames.MadeToMeasure), await SizeOf("Red", "38"));
        return (
            $"{sewn:N}-1_{ready:N}-1",
            [($"Input.Measures[{sewn:N}-{(int)BodyMeasure.Bust}]", "92"), ($"Input.Measures[{sewn:N}-{(int)BodyMeasure.Length}]", "110")]);
    }

    private async Task<(Order Order, string Reference)> PlaceSewn()
    {
        var (cart, fields) = await SewnCart();
        var placed = await SendCheckout(await OpenCheckout(cart), cart, fields);
        IsAtGateway(placed).ShouldBeTrue();
        return ((await Orders()).Single(), Reference(placed));
    }

    /// <summary>In a shop that takes 40 percent first; the deposit is there.</summary>
    private async Task<Order> PlaceWithDeposit()
    {
        await OpenSewingShop();
        var (order, reference) = await PlaceSewn();
        Gateway.Decide(reference, PaymentOutcome.Succeeded);
        await Return(reference);
        return order;
    }

    /// <returns>Of the payment of the rest that begins.</returns>
    private async Task<string> PayRest(Order order)
    {
        var response = await PostForm($"/order/{order.AccessToken}?handler=Pay");
        IsAtGateway(response).ShouldBeTrue();
        return Reference(response);
    }
}
