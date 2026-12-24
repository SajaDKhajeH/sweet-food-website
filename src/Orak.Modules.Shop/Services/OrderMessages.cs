using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Content.Services;
using Orak.Modules.Forms.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// The SMS about an order (SHOP.md §10). They are staged in the unit of work of the change, so each is sent once and
/// only if the change was saved.
/// </summary>
public sealed class OrderMessages(
    OrakDbContext db,
    Outbox outbox,
    IOwnerContactReader contacts,
    ITenantDirectory tenants,
    ITenantContext tenantContext,
    IOptions<SmsOptions> sms,
    ILogger<OrderMessages> logger)
{
    public const string NewTemplate = "orak-order-new";
    public const string PaidTemplate = "orak-order-paid";
    public const string ShippedTemplate = "orak-order-shipped";
    public const string RestTemplate = "orak-order-rest";
    public const string RestPaidTemplate = "orak-order-rest-paid";

    /// <summary>Later nobody waits for the message any more.</summary>
    internal static readonly TimeSpan FailedShownFor = TimeSpan.FromDays(14);

    /// <summary>Whether a buyer who paid gets the address of the order by SMS, so that the page may say so.</summary>
    public bool ReachesBuyer =>
        sms.Value.Provider != SmsOptions.FakeProvider && tenantContext.Tenant?.PrimaryHost is not null;

    /// <param name="orderId">Of the order.</param>
    /// <param name="notifiesOwner">Not when the shop wrote the payment down itself.</param>
    /// <param name="ct">Cancels the operation.</param>
    internal async Task AddPaidAsync(Guid orderId, bool notifiesOwner, CancellationToken ct)
    {
        var order = await db.Set<Order>().AsNoTracking().SingleAsync(o => o.Id == orderId, ct);
        var (business, ownerMobiles, host) = await DescribeShopAsync(ct);
        if (notifiesOwner)
        {
            TellOwner(NewTemplate, order, order.TotalRial, business, ownerMobiles);
        }

        if (host is not null)
        {
            outbox.Add(new SmsMessage(order.Mobile, PaidTemplate, order.ReferenceCode, $"https://{host}/order/{order.AccessToken}", business), orderId);
        }
        else
        {
            logger.LogError("The buyer of order {OrderId} gets no message: the shop has no primary domain", orderId);
        }
    }

    internal async Task AddShippedAsync(Order order, CancellationToken ct)
    {
        var (business, _, _) = await DescribeShopAsync(ct);
        outbox.Add(new SmsMessage(order.Mobile, ShippedTemplate, order.ReferenceCode, order.TrackingCode, business), order.Id);
    }

    /// <summary>Tells the shop that the rest arrived by the gateway: the goods can go out now (ADR-0026).</summary>
    internal async Task AddRestPaidAsync(Guid orderId, decimal amountRial, CancellationToken ct)
    {
        var order = await db.Set<Order>().AsNoTracking().SingleAsync(o => o.Id == orderId, ct);
        var (business, ownerMobiles, _) = await DescribeShopAsync(ct);
        TellOwner(RestPaidTemplate, order, amountRial, business, ownerMobiles);
    }

    /// <summary>Asks the buyer to pay the rest on the page of the order.</summary>
    /// <returns>False when the shop has no address to send.</returns>
    internal async Task<bool> TryAddRestAsync(Order order, CancellationToken ct)
    {
        var (business, _, host) = await DescribeShopAsync(ct);
        if (host is null)
        {
            return false;
        }

        outbox.Add(new SmsMessage(order.Mobile, RestTemplate, order.ReferenceCode, $"https://{host}/order/{order.AccessToken}", business), order.Id);
        return true;
    }

    /// <summary>What became of the messages about an order.</summary>
    internal async Task<IReadOnlyList<OrderFileMessage>> ListAsync(Guid orderId, CancellationToken ct) =>
    [
        .. (await outbox.ListAsync(orderId, ct)).Select(m => new OrderFileMessage(
            m.Id,
            m.Template switch
            {
                NewTemplate => OrderMessageKind.NewToOwner,
                PaidTemplate => OrderMessageKind.Paid,
                RestTemplate => OrderMessageKind.RestAsked,
                RestPaidTemplate => OrderMessageKind.RestPaidToOwner,
                _ => OrderMessageKind.Shipped,
            },
            m.To,
            m.Status,
            m.CreatedAt,
            m.SentAt,
            m.CanBeRetried)),
    ];

    internal Task<bool> TryRetryAsync(Guid messageId, Guid orderId, CancellationToken ct) =>
        outbox.TryRetryAsync(messageId, orderId, ct);

    /// <returns>The orders with a message that did not arrive lately.</returns>
    internal Task<IReadOnlyList<Guid>> ListOrdersWithFailedAsync(DateTimeOffset now, CancellationToken ct) =>
        outbox.ListFailedAsync(now - FailedShownFor, ct);

    /// <summary>Sends what the buyer did not get yet to the corrected number.</summary>
    internal async Task RedirectAsync(Guid orderId, string mobile, CancellationToken ct)
    {
        foreach (var template in new[] { PaidTemplate, RestTemplate, ShippedTemplate })
        {
            await outbox.RedirectAsync(orderId, template, mobile, ct);
        }
    }

    /// <summary>Without anything about the buyer.</summary>
    private void TellOwner(string template, Order order, decimal amountRial, string business, IReadOnlyList<string> mobiles)
    {
        var amount = (amountRial / ShopProductValidator.RialPerToman).ToString("#,0", CultureInfo.InvariantCulture);
        foreach (var mobile in mobiles)
        {
            outbox.Add(new SmsMessage(mobile, template, order.ReferenceCode, amount, business), order.Id);
        }
    }

    private async Task<(string Business, IReadOnlyList<string> OwnerMobiles, string? Host)> DescribeShopAsync(CancellationToken ct)
    {
        var tenant = await tenants.FindAsync(tenantContext.TenantId!.Value, ct);
        var contact = await contacts.FindAsync(ct);
        return (contact?.BusinessName ?? tenant!.Name, contact?.NotificationMobiles ?? [], tenant?.PrimaryHost);
    }
}
