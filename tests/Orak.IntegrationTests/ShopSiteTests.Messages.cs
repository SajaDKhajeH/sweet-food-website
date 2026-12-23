using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Forms.Services;
using Orak.Modules.Forms.Sms;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Messaging;

namespace Orak.IntegrationTests;

/// <summary>The SMS about orders, and the outbox that carries them.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-10")]
    public async Task Messages_AreQueuedOncePerEvent()
    {
        await SaveSettings();
        await SetOwnerMobile("09129998877");
        var (order, reference, _) = await PlaceOrder();
        (await Queue()).ShouldBeEmpty();
        Gateway.Decide(reference, PaymentOutcome.Succeeded);
        await Task.WhenAll(Return(reference), Return(reference), Return(reference));
        await Reconcile();

        var queued = await Queue();
        queued.Select(m => m.ToSms()).ShouldBe(
            [
                new SmsMessage("09129998877", OrderMessages.NewTemplate, order.ReferenceCode, "230,000", "Test shop"),
                new SmsMessage(
                    order.Mobile,
                    OrderMessages.PaidTemplate,
                    order.ReferenceCode,
                    $"{_address.Replace("http:", "https:", StringComparison.Ordinal)}/order/{order.AccessToken}",
                    "Test shop"),
            ],
            ignoreOrder: true);

        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Preparing, null, Ct));
        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, "TR-5", Ct));
        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, "TR-5", Ct));
        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Delivered, null, Ct));
        (await Queue()).Select(m => m.ToSms()).Except(queued.Select(m => m.ToSms())).ShouldBe(
            [new SmsMessage(order.Mobile, OrderMessages.ShippedTemplate, order.ReferenceCode, "TR-5", "Test shop")]);
        (await Queue()).Count.ShouldBe(3);
    }

    [Fact]
    [Trait("Feature", "F-SHP-10")]
    public async Task Messages_WithoutAnOwnerMobile_GoToTheBuyerOnly()
    {
        var (order, _, _) = await PlacePaidOrder();

        (await Queue()).ShouldHaveSingleItem().To.ShouldBe(order.Mobile);
    }

    [Fact]
    [Trait("Feature", "F-SHP-10")]
    public async Task Messages_ShippedWithoutATrackingCode_QueuesNone()
    {
        var (order, _, _) = await PlacePaidOrder();
        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Preparing, null, Ct));
        (await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, "ignored", Ct, hasNoTrackingCode: true))).IsSuccess.ShouldBeTrue();

        (await Queue()).ShouldHaveSingleItem().Subject.ShouldBe(OrderMessages.PaidTemplate);
        var file = (await Handle(s => s.GetAsync(order.Id, Ct))).Value.Details;
        (file.Status, file.TrackingCode).ShouldBe((OrderStatus.Shipped, null));
        (await Html($"/order/{order.AccessToken}")).ShouldContain("ارسال شده");
    }

    [Fact]
    [Trait("Feature", "F-SHP-09")]
    [Trait("Feature", "F-SHP-10")]
    public async Task TrackingCode_CorrectedOnTheWay_IsSentOnlyWhenAsked()
    {
        var (order, _, _) = await PlacePaidOrder();
        Task<Orak.SharedKernel.Results.Result> Correct(string? code, bool notify) => Handle(s => s.CorrectTrackingCodeAsync(order.Id, code, notify, Ct));
        async Task<string?[]> Sent() =>
            [.. (await Queue()).Select(m => m.ToSms()).Where(m => m.Template == OrderMessages.ShippedTemplate).Select(m => m.Value)];

        // Not on its way yet.
        (await Correct("TR-1", true)).Error!.Code.ShouldBe("shop.order.conflict");
        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Preparing, null, Ct));
        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Shipped, "TR-1", Ct));

        (await Correct(" ", true)).Error!.Details![OrderService.ErrorField].ShouldBe("TrackingCode");
        (await Correct("TR-2", false)).IsSuccess.ShouldBeTrue();
        (await Sent()).ShouldBe(["TR-1"]);
        (await Correct("TR-3", true)).IsSuccess.ShouldBeTrue();
        (await Sent()).ShouldBe(["TR-1", "TR-3"], ignoreOrder: true);
        (await Html($"/order/{order.AccessToken}")).ShouldContain("TR-3");
        (await Audits("Order.TrackingCodeCorrected")).ShouldBe(2);

        await Handle(s => s.AdvanceAsync(order.Id, OrderStatus.Delivered, null, Ct));
        (await Correct("TR-4", true)).Error!.Code.ShouldBe("shop.order.conflict");
    }

    [Fact]
    [Trait("Feature", "F-FRM-06")]
    public async Task Outbox_IsSentOnceEvenByTwoDispatchers()
    {
        var (order, _, _) = await PlacePaidOrder();
        var dispatcher = site.App.Services.GetRequiredService<OutboxDispatcher>();

        await Task.WhenAll(dispatcher.RunAsync(Ct), dispatcher.RunAsync(Ct), dispatcher.RunAsync(Ct));
        await dispatcher.RunAsync(Ct);

        site.App.Services.GetRequiredService<FakeSmsSender>().Sent.Count(m => m.Code == order.ReferenceCode).ShouldBe(1);
        var message = (await Queue()).Single();
        (message.Status, message.Attempts, message.SentAt.HasValue).ShouldBe((OutboxStatus.Sent, 1, true));
    }

    [Fact]
    [Trait("Feature", "F-FRM-06")]
    [Trait("Feature", "F-SHP-10")]
    public async Task Outbox_ProviderThatFails_IsAskedAgainAndGivenUpInTheEnd()
    {
        var (order, _, _) = await PlacePaidOrder();
        var sender = new RefusingSender();
        var services = site.App.Services;
        var dispatcher = new OutboxDispatcher(
            new ScopesWith(services.GetRequiredService<IServiceScopeFactory>(), sender),
            site.Clock,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OutboxDispatcher>.Instance);

        await dispatcher.RunAsync(Ct);
        await dispatcher.RunAsync(Ct);
        sender.Codes.Count(c => c == order.ReferenceCode).ShouldBe(1);
        for (var i = 0; i < 10; i++)
        {
            site.Clock.Advance(TimeSpan.FromHours(7));
            await dispatcher.RunAsync(Ct);
        }

        sender.Codes.Count(c => c == order.ReferenceCode).ShouldBe(OutboxDispatcher.MaxAttempts);
        (await Queue()).Single().Status.ShouldBe(OutboxStatus.Failed);
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);
    }

    [Fact]
    [Trait("Feature", "F-FRM-06")]
    public async Task Outbox_FinishedMessages_AreRemovedAfterAWhile()
    {
        await PlacePaidOrder();
        var dispatcher = site.App.Services.GetRequiredService<OutboxDispatcher>();
        async Task<int> LeftAfter(TimeSpan time)
        {
            site.Clock.Advance(time);
            await dispatcher.CleanAsync(Ct);
            return (await Queue()).Count;
        }

        // One that was not sent yet is never old enough.
        (await LeftAfter(TimeSpan.FromDays(100))).ShouldBe(1);
        await dispatcher.RunAsync(Ct);
        (await LeftAfter(OutboxDispatcher.KeepSentFor - TimeSpan.FromHours(1))).ShouldBe(1);
        (await LeftAfter(TimeSpan.FromHours(2))).ShouldBe(0);

        await AddAnother();
        await Change(db => db.Set<OutboxMessage>().ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, OutboxStatus.Failed), Ct));
        (await LeftAfter(OutboxDispatcher.KeepFailedFor - TimeSpan.FromHours(1))).ShouldBe(1);
        (await LeftAfter(TimeSpan.FromHours(2))).ShouldBe(0);

        Task AddAnother() => Change(async db =>
        {
            db.Add(OutboxMessage.For(new SmsMessage(Mobile, "x", "1"), site.Clock.GetUtcNow()));
            await db.SaveChangesAsync(Ct);
        });
    }

    private Task SetOwnerMobile(string mobile) => Change(db => db.Set<Orak.Modules.Content.Domain.SiteSettings>()
        .ExecuteUpdateAsync(s => s.SetProperty(x => x.NotificationMobile, mobile), Ct));

    private async Task<List<OutboxMessage>> Queue()
    {
        List<OutboxMessage> messages = [];
        await Change(async db => messages = await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(Ct));
        return messages;
    }

    /// <summary>Answers with an error and an exception in turn.</summary>
    private sealed class RefusingSender : ISmsSender
    {
        public List<string> Codes { get; } = [];

        public Task<Orak.SharedKernel.Results.Result> SendAsync(SmsMessage message, CancellationToken ct)
        {
            Codes.Add(message.Code);
            return Codes.Count(c => c == message.Code) % 2 == 0
                ? throw new InvalidOperationException("broken")
                : Task.FromResult(Orak.SharedKernel.Results.Result.Failure(new("x", "x")));
        }
    }

    private sealed class ScopesWith(IServiceScopeFactory scopes, ISmsSender sender) : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => new Scope(scopes.CreateScope(), sender);

        private sealed class Scope(IServiceScope inner, ISmsSender sender) : IServiceScope, IServiceProvider
        {
            public IServiceProvider ServiceProvider => this;

            public object? GetService(Type serviceType) =>
                serviceType == typeof(ISmsSender) ? sender : inner.ServiceProvider.GetService(serviceType);

            public void Dispose() => inner.Dispose();
        }
    }
}
