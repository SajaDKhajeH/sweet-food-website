using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>What the staff does with an order, and what the buyer then sees of it.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-09")]
    [Trait("Feature", "F-SHP-11")]
    public async Task Order_IsHandledStepByStep()
    {
        var (order, _, _) = await PlacePaidOrder();
        foreach (var skipped in new[] { OrderStatus.Shipped, OrderStatus.Delivered, OrderStatus.Paid, OrderStatus.Expired })
        {
            (await Handle(s => s.AdvanceAsync(order.Id, skipped, "x", Ct))).Error!.Code.ShouldBe("shop.order.conflict");
        }

        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Preparing, "ignored", Ct))).IsSuccess.ShouldBeTrue();
        foreach (var missing in new[] { null, " ", new string('1', 51) })
        {
            var error = (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, missing, Ct))).Error!;
            (error.Code, error.Details![OrderService.ErrorField]).ShouldBe(("shop.order.tracking_code_invalid", "TrackingCode"));
        }

        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, " ۱۲۳۴۵ ", Ct))).IsSuccess.ShouldBeTrue();
        var html = await Html($"/order/{order.AccessToken}");
        html.ShouldContain("ارسال شده");
        html.ShouldContain("12345");

        // Too late to cancel.
        (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct))).Error!.Code.ShouldBe("shop.order.conflict");
        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Delivered, null, Ct))).IsSuccess.ShouldBeTrue();
        var file = (await Handle(s => s.GetAsync(order.Id, Ct))).Value;
        (file.NextStatus, file.CanBeCancelled, file.Mobile, file.Details.TrackingCode).ShouldBe((null, false, "09121234567", "12345"));
        (await Audits("Order.StatusChanged")).ShouldBe(3);
    }

    [Fact]
    [Trait("Feature", "F-SHP-09")]
    public async Task Cancel_PaidOrder_ReturnsTheStockOnceAndLeavesARefund()
    {
        var (order, _, variant) = await PlacePaidOrder();
        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Preparing, null, Ct))).IsSuccess.ShouldBeTrue();

        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct))));

        results.Count(r => r.IsSuccess).ShouldBe(1);
        results.Where(r => !r.IsSuccess).ShouldAllBe(r => r.Error!.Code == "shop.order.conflict");
        (await Stock(variant)).ShouldBe(10);
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Cancelled);
        (await Html($"/order/{order.AccessToken}")).ShouldContain("باید به شما برگردد");
        var payment = (await Handle(s => s.GetAsync(order.Id, Ct))).Value.Payments.ShouldHaveSingleItem();
        payment.IsRefundDue.ShouldBeTrue();

        var error = (await Handle(s => s.RecordRefundAsync(payment.Id, " ", null, Ct))).Error!;
        (error.Code, error.Details![OrderService.ErrorField]).ShouldBe(("shop.order.refund_reference_invalid", "RefundReference"));
        (await Handle(s => s.RecordRefundAsync(payment.Id, "۹۸۷", " by card ", Ct))).IsSuccess.ShouldBeTrue();
        (await Handle(s => s.RecordRefundAsync(payment.Id, "1", null, Ct))).Error!.Code.ShouldBe("shop.order.conflict");

        payment = (await Handle(s => s.GetAsync(order.Id, Ct))).Value.Payments.Single();
        (payment.IsRefundDue, payment.RefundReference, payment.RefundNote).ShouldBe((false, "987", "by card"));
        var html = await Html($"/order/{order.AccessToken}");
        html.ShouldContain("به شما برگردانده شده است");
        html.ShouldNotContain("by card");
        (await Audits("Order.Cancelled"), await Audits("OrderPayment.Refunded")).ShouldBe((1, 1));
    }

    [Fact]
    [Trait("Feature", "F-SHP-09")]
    [Trait("Feature", "F-SHP-08")]
    public async Task Cancel_WhileTheBuyerIsPaying_LeavesARefundToo()
    {
        var (order, reference, variant) = await PlaceOrder();
        (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct))).IsSuccess.ShouldBeTrue();
        (await Stock(variant)).ShouldBe(10);
        (await Payments()).Single().RequiresRefund.ShouldBeFalse();

        Gateway.Decide(reference, PaymentOutcome.Succeeded);
        await Return(reference);

        (await Orders()).Single().Status.ShouldBe(OrderStatus.Cancelled);
        (await Payments()).Single().RequiresRefund.ShouldBeTrue();
        (await Stock(variant)).ShouldBe(10);
    }

    [Fact]
    [Trait("Feature", "F-SHP-09")]
    public async Task List_FiltersSearchesAndPutsRefundsFirst()
    {
        var variant = await AddOrderable();
        var cart = $"{variant:N}-1";
        async Task<string> Place(string mobile)
        {
            var known = (await Orders()).Select(o => o.Id).ToHashSet();
            await SendCheckout(await OpenCheckout(cart), cart, ("Input.Mobile", mobile));
            return (await Orders()).Single(o => !known.Contains(o.Id)).ReferenceCode;
        }

        var old = await Place("09121110001");
        site.Clock.Advance(TimeSpan.FromDays(3));
        var middle = await Place("09121110002");
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        var last = await Place("09121110003");
        async Task<string[]> List(OrderFilter filter) =>
            [.. (await Handle(s => s.ListAsync(filter, 1, Ct))).Value.Items.Select(i => i.ReferenceCode)];

        (await List(new())).ShouldBe([last, middle, old]);
        (await List(new(Period: OrderPeriod.Week))).Length.ShouldBe(3);
        (await List(new(Period: OrderPeriod.Today))).ShouldNotContain(old);
        (await List(new(Search: "+۹۸۹۱۲۱۱۱۰۰۰۲"))).ShouldBe([middle]);
        (await List(new(Search: $" {last[^4..].ToLowerInvariant()} "))).ShouldBe([last]);
        (await List(new(Status: OrderStatus.Paid))).ShouldBeEmpty();
        (await Handle(s => s.ListAsync(new(), 2, Ct))).Value.ShouldSatisfyAllConditions(
            p => p.Items.ShouldBeEmpty(), p => p.TotalCount.ShouldBe(3));

        var refund = (await Orders()).Single(o => o.ReferenceCode == old).Id;
        await Change(db => db.Set<OrderPayment>().Where(p => p.OrderId == refund)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.RequiresRefund, true), Ct));
        (await List(new())).ShouldBe([old, last, middle]);

        // The queues of the staff, and how many are in each.
        await Change(db => db.Set<Order>().Where(o => o.ReferenceCode == last)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Paid), Ct));
        await Change(db => db.Set<Order>().Where(o => o.ReferenceCode == middle)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Preparing), Ct));
        (await List(new(Queue: OrderQueue.NeedsAction))).ShouldBe([old, last]);
        (await List(new(Queue: OrderQueue.Preparing))).ShouldBe([middle]);
        (await List(new(Queue: OrderQueue.Shipped))).ShouldBeEmpty();
        (await Handle(s => s.CountAsync(Ct))).Value.ShouldBe(new OrderCounts(
            NeedsAction: 2, ToPrepare: 1, Preparing: 1, Shipped: 0, RefundDue: 1, PaymentUnclear: 0, MessageFailed: 0, RestDue: 0, Total: 3));
        await Change(db => db.Set<Order>().Where(o => o.Id == refund)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Paid), Ct));
        (await Handle(s => s.CountAsync(Ct))).Value.NeedsAction.ShouldBe(2, "an order that waits for two things is one order");
        (await Handle(s => s.CountOpenAsync(Ct))).Value.ShouldBe(2);
        (await Handle(s => s.ListLatestAsync(2, Ct))).Value.Select(i => i.ReferenceCode).ShouldBe([last, middle], "whatever is due");
    }

    [Fact]
    [Trait("Feature", "F-SHP-09")]
    public async Task List_PagesGoOnFromTheRefundsToTheOthers()
    {
        var variant = await AddOrderable();
        await Change(db => db.Set<ShopProductVariant>().ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, 100m), Ct));
        for (var i = 0; i < 28; i++)
        {
            await SellInStore(variant, "1");
            site.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        Guid[] newestFirst = [.. (await Orders()).OrderByDescending(o => o.CreatedAt).Select(o => o.Id)];
        Guid[] oldestFirst = [.. newestFirst.Reverse()];
        await Change(async db =>
        {
            db.AddRange(oldestFirst.Select(id => new OrderPayment(id, "Fake", $"{id:N}", 1000, site.Clock.GetUtcNow())));
            await db.SaveChangesAsync(Ct);
        });
        foreach (var refunds in new[] { 3, 25, 26, 28 })
        {
            Guid[] due = [.. oldestFirst.Take(refunds)];
            await Change(db => db.Set<OrderPayment>().Where(p => due.Contains(p.OrderId))
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.RequiresRefund, true), Ct));

            var first = (await Handle(s => s.ListAsync(new(), 1, Ct))).Value;
            var second = (await Handle(s => s.ListAsync(new(), 2, Ct))).Value;

            (first.TotalCount, first.Items.Count, second.Items.Count).ShouldBe((28, 25, 3));
            first.Items.Concat(second.Items).Select(i => i.Id).ShouldBe(
                [.. newestFirst.Where(due.Contains), .. newestFirst.Except(due)], $"{refunds} refunds");
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-09")]
    public async Task Orders_OfAnotherTenantOrWithoutPermission_AreClosed()
    {
        var (order, _, _) = await PlacePaidOrder();
        var payment = (await Payments()).Single().Id;
        async Task<string[]> Codes() =>
        [
            .. new[]
            {
                await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Preparing, null, Ct)),
                await Handle<Result>(async s => await s.GetAsync(order.Id, Ct)),
                await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct)),
                await Handle(s => s.RecordRefundAsync(payment, "1", null, Ct)),
                await Handle(s => s.CorrectTrackingCodeAsync(order.Id, "1", false, Ct)),
                await Handle<Result>(async s => await s.CountAsync(Ct)),
                await Handle<Result>(async s => await s.CountOpenAsync(Ct)),
                await Handle<Result>(async s => await s.ListLatestAsync(5, Ct)),
                await Handle(s => s.ChangeRecipientAsync(order.Id, new() { FullName = "x", Mobile = "09120000000", Province = "x", City = "x", Address = "x", PostalCode = "1234567890" }, Ct)),
                await Handle(s => s.AddNoteAsync(order.Id, "x", Ct)),
                await Handle(s => s.RetryMessageAsync(order.Id, order.Id, Ct)),
            }.Select(r => r.Error?.Code ?? "ok"),
        ];

        var tenant = _tenant;
        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Codes()).ShouldBe(["shop.order.not_found", "shop.order.not_found", "shop.order.not_found", "shop.order.conflict", "shop.order.not_found", "ok", "ok", "ok", "shop.order.not_found", "shop.order.not_found", "shop.order.not_found"]);
        (await Handle(s => s.CountAsync(Ct))).Value.Total.ShouldBe(0);
        (await Handle(s => s.CountOpenAsync(Ct))).Value.ShouldBe(0);
        (await Handle(s => s.ListLatestAsync(5, Ct))).Value.ShouldBeEmpty();
        (await Handle(s => s.ListAsync(new(), 1, Ct))).Value.TotalCount.ShouldBe(0);
        _tenant = tenant;

        var user = (TestUser)site.App.Services.GetRequiredService<ICurrentUser>();
        try
        {
            user.Role = null;
            (await Codes()).ShouldAllBe(c => c == "identity.access.denied");
            user.Role = Roles.TenantEditor;
            (await Codes()).ShouldBe(["ok", "ok", "identity.access.denied", "identity.access.denied", "shop.order.conflict", "ok", "ok", "ok", "ok", "ok", "shop.order.message_not_retried"]);
        }
        finally
        {
            user.Role = Roles.TenantOwner;
        }
    }

    private async Task<(Order Order, string Reference, Guid Variant)> PlacePaidOrder()
    {
        var placed = await PlaceOrder();
        Gateway.Decide(placed.Reference, PaymentOutcome.Succeeded);
        await Return(placed.Reference);
        return placed;
    }

    private async Task<T> Handle<T>(Func<OrderService, Task<T>> action)
    {
        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(_tenant);
        return await action(scope.ServiceProvider.GetRequiredService<OrderService>());
    }
}
