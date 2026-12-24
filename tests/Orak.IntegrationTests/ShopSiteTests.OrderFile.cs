using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Forms.Services;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>What the staff sees of an order and corrects: history, notes, payments, messages, the recipient and returns.</summary>
public sealed partial class ShopSiteTests
{
    private TestUser CurrentUser => (TestUser)site.App.Services.GetRequiredService<ICurrentUser>();

    [Fact]
    [Trait("Feature", "F-SHP-22")]
    public async Task History_TellsWhatHappenedWhenAndByWhom()
    {
        var (order, _, _) = await PlacePaidOrder();
        var foreign = await AddStaff("Somebody else", (await AddTenant(Vertical.FabricShop)).Id);
        var before = CurrentUser.UserId;
        CurrentUser.UserId = await AddStaff("Sara", _tenant);
        try
        {
            site.Clock.Advance(TimeSpan.FromHours(1));
            var prepared = site.Clock.GetUtcNow();
            (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Preparing, null, Ct))).IsSuccess.ShouldBeTrue();
            site.Clock.Advance(TimeSpan.FromHours(1));
            (await Handle(s => s.AddNoteAsync(order.Id, " زنگ زدم ", Ct))).IsSuccess.ShouldBeTrue();
            CurrentUser.UserId = foreign;
            site.Clock.Advance(TimeSpan.FromHours(1));
            (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.OutOfStock, Ct))).IsSuccess.ShouldBeTrue();

            var file = (await Handle(s => s.GetAsync(order.Id, Ct))).Value;

            file.History.Select(e => (e.Kind, e.ActorName, e.Note)).ShouldBe(
            [
                (OrderEventKind.Cancelled, null, null),
                (OrderEventKind.Note, "Sara", "زنگ زدم"),
                (OrderEventKind.Preparing, "Sara", null),
                (OrderEventKind.Paid, null, null),
            ]);
            file.TimeOf(OrderEventKind.Preparing)!.Value.ShouldBe(prepared, TimeSpan.FromMilliseconds(1));
            file.TimeOf(OrderEventKind.Shipped).ShouldBeNull();
            (file.CancelReason, file.Source, file.PlacedBy).ShouldBe((OrderCancelReason.OutOfStock, OrderSource.Site, null));
            (await Html($"/order/{order.AccessToken}")).ShouldNotContain("زنگ زدم");
        }
        finally
        {
            CurrentUser.UserId = before;
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-22")]
    public async Task CancelAndNote_NeedWhatTheyAreAbout()
    {
        var (order, _, _) = await PlacePaidOrder();

        foreach (var reason in new OrderCancelReason?[] { null, (OrderCancelReason)9 })
        {
            var error = (await Handle(s => s.CancelAsync(order.Id, reason, Ct))).Error!;
            (error.Code, error.Details![OrderService.ErrorField]).ShouldBe(("shop.order.cancel_reason_required", "CancelReason"));
        }

        (await Handle(s => s.AddNoteAsync(order.Id, " ", Ct))).Error!.Code.ShouldBe("shop.order.note_required");
        (await Handle(s => s.AddNoteAsync(order.Id, new string('x', 501), Ct))).Error!.Code.ShouldBe("shop.catalog.text_too_long");
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);
    }

    [Fact]
    [Trait("Feature", "F-SHP-23")]
    public async Task UnclearPayment_WaitsForTheOwnerAndIsClosedWithANote()
    {
        var (order, payment, _) = await GiveUpAPayment();
        var file = (await Handle(s => s.GetAsync(order.Id, Ct))).Value;
        var attempt = file.Attempts.ShouldHaveSingleItem();
        (attempt.IsUnclear, attempt.IsOpen, attempt.Reference).ShouldBe((true, false, payment.GatewayReference));
        file.History[0].Kind.ShouldBeOneOf(OrderEventKind.PaymentUnclear, OrderEventKind.Expired);
        var counts = (await Handle(s => s.CountAsync(Ct))).Value;
        (counts.NeedsAction, counts.PaymentUnclear).ShouldBe((1, 1));
        (await Handle(s => s.ListAsync(new(Queue: OrderQueue.NeedsAction), 1, Ct))).Value.Items.Single().IsPaymentUnclear.ShouldBeTrue();

        Gateway.Decide(payment.GatewayReference, PaymentOutcome.Unknown);
        (await Review(s => s.AskAgainAsync(payment.Id, Ct))).Error!.Code.ShouldBe("shop.payment.still_unclear");
        (await Review(s => s.ReviewAsync(payment.Id, " ", Ct))).Error!.Details![OrderService.ErrorField].ShouldBe("ReviewNote");
        (await Review(s => s.ReviewAsync(payment.Id, "پولی نیامده", Ct))).IsSuccess.ShouldBeTrue();
        (await Review(s => s.ReviewAsync(payment.Id, "again", Ct))).Error!.Code.ShouldBe("shop.order.conflict");

        file = (await Handle(s => s.GetAsync(order.Id, Ct))).Value;
        (file.Attempts.Single().IsUnclear, file.Attempts.Single().ReviewNote, file.Details.Status)
            .ShouldBe((false, "پولی نیامده", OrderStatus.Expired), "a note never pays an order");
        (await Handle(s => s.CountAsync(Ct))).Value.NeedsAction.ShouldBe(0);
        (await Audits("OrderPayment.Reviewed")).ShouldBe(1);
    }

    [Theory]
    [Trait("Feature", "F-SHP-23")]
    [InlineData(PaymentOutcome.Succeeded, OrderStatus.Paid, 9)]
    [InlineData(PaymentOutcome.NotPaid, OrderStatus.Expired, 10)]
    public async Task UnclearPayment_TheGatewayIsAskedAgain(PaymentOutcome answer, OrderStatus status, int stock)
    {
        var (_, payment, variant) = await GiveUpAPayment();
        Gateway.Decide(payment.GatewayReference, answer);

        (await Review(s => s.AskAgainAsync(payment.Id, Ct))).Value.ShouldBe(answer);

        (await Orders()).Single().Status.ShouldBe(status);
        (await Stock(variant)).ShouldBe(stock);
        (await Handle(s => s.CountAsync(Ct))).Value.PaymentUnclear.ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-SHP-23")]
    public async Task UnclearPayment_OfAnotherTenantOrForAnEditor_IsClosed()
    {
        var (_, payment, _) = await GiveUpAPayment();
        var tenant = _tenant;
        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Review(s => s.ReviewAsync(payment.Id, "x", Ct))).Error!.Code.ShouldBe("shop.order.conflict");
        (await Review(s => s.AskAgainAsync(payment.Id, Ct))).Error!.Code.ShouldBe("shop.order.conflict");
        _tenant = tenant;
        await AsEditor(async () =>
        {
            (await Review(s => s.ReviewAsync(payment.Id, "x", Ct))).Error!.Code.ShouldBe("identity.access.denied");
            (await Review(s => s.AskAgainAsync(payment.Id, Ct))).Error!.Code.ShouldBe("identity.access.denied");
        });
    }

    [Fact]
    [Trait("Feature", "F-SHP-24")]
    public async Task Message_ThatFailed_IsShownAndSentAgainAFewTimes()
    {
        var (order, _, _) = await PlacePaidOrder();
        var other = Guid.CreateVersion7();
        async Task<OrderFileMessage> Shown() => (await Handle(s => s.GetAsync(order.Id, Ct))).Value.Messages.ShouldHaveSingleItem();
        Task Fail(int attempts) => Change(db => db.Set<OutboxMessage>()
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, OutboxStatus.Failed).SetProperty(m => m.Attempts, attempts), Ct));
        var queued = await Shown();
        (queued.Kind, queued.Status, queued.CanBeRetried).ShouldBe((OrderMessageKind.Paid, OutboxStatus.Pending, false));
        (await Handle(s => s.RetryMessageAsync(order.Id, queued.Id, Ct))).Error!.Code.ShouldBe("shop.order.message_not_retried");

        await Fail(OutboxDispatcher.MaxAttempts);
        (await Shown()).CanBeRetried.ShouldBeTrue();
        (await Handle(s => s.CountAsync(Ct))).Value.MessageFailed.ShouldBe(1);
        (await Handle(s => s.ListAsync(new(Queue: OrderQueue.MessageFailed), 1, Ct))).Value.Items.Single().Id.ShouldBe(order.Id);
        (await Handle(s => s.RetryMessageAsync(other, queued.Id, Ct))).Error!.Code.ShouldBe("shop.order.not_found");
        (await Handle(s => s.RetryMessageAsync(order.Id, queued.Id, Ct))).IsSuccess.ShouldBeTrue();
        (await Handle(s => s.CountAsync(Ct))).Value.MessageFailed.ShouldBe(0);
        await site.App.Services.GetRequiredService<OutboxDispatcher>().RunAsync(Ct);
        (await Shown()).Status.ShouldBe(OutboxStatus.Sent);

        await Fail(OutboxDispatcher.MaxAttempts + Outbox.MaxRetries);
        (await Shown()).CanBeRetried.ShouldBeFalse();
        (await Handle(s => s.RetryMessageAsync(order.Id, queued.Id, Ct))).IsSuccess.ShouldBeFalse();
        site.Clock.Advance(TimeSpan.FromDays(15));
        (await Handle(s => s.CountAsync(Ct))).Value.MessageFailed.ShouldBe(0, "nobody waits for it any more");
    }

    [Fact]
    [Trait("Feature", "F-SHP-25")]
    public async Task Recipient_IsCorrectedUntilTheParcelLeaves()
    {
        await SaveSettings();
        await SetOwnerMobile("09129998877");
        var (order, _, _) = await PlacePaidOrder();
        var input = new RecipientInput
        {
            FullName = "Maryam",
            Mobile = "۰۹۱۲۷۷۷۶۶۵۵",
            Province = "فارس",
            City = "Shiraz",
            Address = "Street 2",
            PostalCode = "۷۱۲۳۴-۵۶۷۸۹",
        };

        var errors = (await Handle(s => s.ChangeRecipientAsync(order.Id, new RecipientInput { FullName = "x" }, Ct))).Error!;
        errors.Others.Prepend(errors).Select(e => e.Details![OrderService.ErrorField])
            .ShouldBe(["Mobile", "Province", "City", "Address", "PostalCode"], ignoreOrder: true);
        (await Handle(s => s.ChangeRecipientAsync(order.Id, input, Ct))).IsSuccess.ShouldBeTrue();

        var file = (await Handle(s => s.GetAsync(order.Id, Ct))).Value;
        (file.Mobile, file.Details.FullName, file.Details.City, file.Details.PostalCode, file.Details.TotalToman)
            .ShouldBe(("09127776655", "Maryam", "Shiraz", "7123456789", 230_000));
        file.History[0].Kind.ShouldBe(OrderEventKind.RecipientChanged);
        (await Queue()).ToDictionary(m => m.Subject!, m => m.To).ShouldBe(
            new Dictionary<string, string> { [OrderMessages.NewTemplate] = "09129998877", [OrderMessages.PaidTemplate] = "09127776655" },
            ignoreOrder: true);

        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Preparing, null, Ct));
        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, "1", Ct));
        (await Handle(s => s.ChangeRecipientAsync(order.Id, input, Ct))).Error!.Code.ShouldBe("shop.order.conflict");
    }

    [Fact]
    [Trait("Feature", "F-SHP-27")]
    public async Task Return_IsLimitedToWhatIsLeftAndRestocksOnlyWhenAsked()
    {
        var (order, _, variant) = await PlacePaidOrder();
        var form = (await Returns(s => s.StartAsync(order.Id, Ct))).Value;
        var line = form.Input.Lines.ShouldHaveSingleItem();
        (form.LeftToman, line.QuantityLeft, line.AmountLeftToman).ShouldBe((230_000, 1, 185_000));

        async Task<string?> Send(string? quantity, string? amount, string? other = null, bool restock = false, string? reference = null)
        {
            var input = (await Returns(s => s.StartAsync(order.Id, Ct))).Value.Input;
            (input.Reason, input.OtherToman, input.RefundReference) = (OrderReturnReason.TooShort, other, reference);
            if (input.Lines.Count > 0)
            {
                (input.Lines[0].Quantity, input.Lines[0].AmountToman, input.Lines[0].Restock) = (quantity, amount, restock);
            }

            return (await Returns(s => s.CreateAsync(order.Id, input, Ct))).Error?.Code;
        }

        (await Send(null, null)).ShouldBe("shop.return.empty");
        (await Send("1.5", "10")).ShouldBe("shop.return.quantity_invalid");
        (await Send(null, "10")).ShouldBe("shop.return.quantity_invalid");
        (await Send("1", "185001")).ShouldBe("shop.return.amount_invalid");
        (await Send("1", "185000", "45001")).ShouldBe("shop.return.too_much");
        (await Send("1", "1.5")).ShouldBe("shop.return.amount_invalid");
        (await Stock(variant)).ShouldBe(9);

        (await Send("۰٫۲۵", "46250")).ShouldBeNull();
        (await Stock(variant)).ShouldBe(9);
        var file = (await Handle(s => s.GetAsync(order.Id, Ct))).Value;
        var back = file.Returns.ShouldHaveSingleItem();
        (back.AmountToman, back.IsRefundDue, back.Lines.Single().Quantity).ShouldBe((46_250, true, 0.25m));
        (await Handle(s => s.CountAsync(Ct))).Value.RefundDue.ShouldBe(1);
        (await Html($"/order/{order.AccessToken}")).ShouldContain("۴۶٬۲۵۰ تومان از این سفارش باید به شما برگردد");
        (await Returns(s => s.RecordRefundAsync(back.Id, " ", Ct))).Error!.Code.ShouldBe("shop.order.refund_reference_invalid");
        (await Returns(s => s.RecordRefundAsync(back.Id, "77", Ct))).IsSuccess.ShouldBeTrue();
        (await Returns(s => s.RecordRefundAsync(back.Id, "78", Ct))).Error!.Code.ShouldBe("shop.order.conflict");
        (await Html($"/order/{order.AccessToken}")).ShouldContain("۴۶٬۲۵۰ تومان از این سفارش به شما برگردانده شده است");

        (await Send("1", "1")).ShouldBe("shop.return.quantity_invalid");
        (await Send("0.5", "1000", restock: true, reference: "79")).ShouldBeNull();
        (await Stock(variant)).ShouldBe(9.5m);
        (await Handle(s => s.CountAsync(Ct))).Value.RefundDue.ShouldBe(0);

        // The rest: a quarter of a metre and the money that did not go back yet.
        (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct))).IsSuccess.ShouldBeTrue();
        (await Stock(variant)).ShouldBe(9.75m);
        (await Handle(s => s.GetAsync(order.Id, Ct))).Value.Payments.Single().RefundToman.ShouldBe(230_000 - 47_250);
        (await Returns(s => s.StartAsync(order.Id, Ct))).Error!.Code.ShouldBe("shop.order.conflict");
        (await Audits("Order.Returned"), await Audits("OrderReturn.Refunded")).ShouldBe((2, 1));
    }

    [Fact]
    [Trait("Feature", "F-SHP-27")]
    public async Task Return_SentTwiceAtOnce_GoesBackOnce()
    {
        var (order, _, variant) = await PlacePaidOrder();
        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Returns(s => s.CreateAsync(
            order.Id,
            new OrderReturnInput
            {
                Reason = OrderReturnReason.Defective,
                Lines = [new() { LineId = order.Lines.Single().Id, Quantity = "1", AmountToman = "185000", Restock = true }],
            },
            Ct))));

        results.Count(r => r.IsSuccess).ShouldBe(1);
        (await Stock(variant)).ShouldBe(10);
    }

    [Fact]
    [Trait("Feature", "F-SHP-27")]
    public async Task Return_WithTheSameLineTwice_IsRefused()
    {
        var (order, _, variant) = await PlacePaidOrder();
        OrderReturnLineInput Line() => new() { LineId = order.Lines.Single().Id, Quantity = "1", Restock = true };

        var error = (await Returns(s => s.CreateAsync(
            order.Id, new OrderReturnInput { Reason = OrderReturnReason.Defective, Lines = [Line(), Line()] }, Ct))).Error!;

        error.Code.ShouldBe("shop.return.quantity_invalid");
        (await Stock(variant)).ShouldBe(9);
    }

    [Fact]
    [Trait("Feature", "F-SHP-23")]
    public async Task Review_LocksTheOrderBeforeThePayment_AsAnAnswerOfTheGatewayDoes()
    {
        var (order, payment, _) = await GiveUpAPayment();
        Task<Result> reviewed = null!;

        await Change(async db =>
        {
            await using var answer = await db.Database.BeginTransactionAsync(Ct);
            await db.Set<Order>().Where(o => o.Id == order.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, o => o.Status), Ct);
            reviewed = Review(s => s.ReviewAsync(payment.Id, "x", Ct));
            await UntilSomebodyWaits();

            // Would be a deadlock if the other one held it.
            await db.Set<OrderPayment>().ExecuteUpdateAsync(s => s.SetProperty(p => p.BankReference, "x"), Ct);
            await answer.CommitAsync(Ct);
        });

        (await reviewed).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Feature", "F-SHP-27")]
    public async Task Return_OfAnotherTenantOrForAnEditor_IsClosed()
    {
        var (order, _, _) = await PlacePaidOrder();
        await AsEditor(async () =>
        {
            (await Returns(s => s.StartAsync(order.Id, Ct))).Error!.Code.ShouldBe("identity.access.denied");
            (await Returns(s => s.CreateAsync(order.Id, new(), Ct))).Error!.Code.ShouldBe("identity.access.denied");
            (await Returns(s => s.RecordRefundAsync(order.Id, "1", Ct))).Error!.Code.ShouldBe("identity.access.denied");
        });
        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Returns(s => s.CreateAsync(order.Id, new() { OtherToman = "1", Reason = OrderReturnReason.Other }, Ct)))
            .Error!.Code.ShouldBe("shop.order.conflict");
    }

    private async Task<(Order Order, OrderPayment Payment, Guid Variant)> GiveUpAPayment()
    {
        var (order, reference, variant) = await PlaceOrder();
        Gateway.Decide(reference, PaymentOutcome.Unknown);
        site.Clock.Advance(TimeSpan.FromHours(24));
        await Reconcile();
        return (order, (await Payments()).Single(), variant);
    }

    private async Task<Guid> AddStaff(string name, Guid tenant)
    {
        var user = ApplicationUser.CreateForTenant(tenant, $"0935{Random.Shared.Next(1_000_000, 9_999_999)}", name);
        user.NormalizedUserName = user.UserName;
        await Change(async db =>
        {
            db.Add(user);
            await db.SaveChangesAsync(Ct);
        });
        return user.Id;
    }

    private async Task AsEditor(Func<Task> action)
    {
        CurrentUser.Role = Roles.TenantEditor;
        try
        {
            await action();
        }
        finally
        {
            CurrentUser.Role = Roles.TenantOwner;
        }
    }

    private Task<T> Review<T>(Func<PaymentReviewService, Task<T>> action) => Use(action);

    private Task<T> Returns<T>(Func<OrderReturnService, Task<T>> action) => Use(action);

    private async Task<T> Use<TService, T>(Func<TService, Task<T>> action)
        where TService : notnull
    {
        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(_tenant);
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
