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

    /// <summary>Whether a buyer who paid gets the address of the order by SMS, so that the page may say so.</summary>
    public bool ReachesBuyer =>
        sms.Value.Provider != SmsOptions.FakeProvider && tenantContext.Tenant?.PrimaryHost is not null;

    internal async Task AddPaidAsync(Guid orderId, CancellationToken ct)
    {
        var order = await db.Set<Order>().AsNoTracking().SingleAsync(o => o.Id == orderId, ct);
        var (business, ownerMobile, host) = await DescribeShopAsync(ct);
        if (ownerMobile is not null)
        {
            // Without anything about the buyer.
            var amount = (order.TotalRial / ShopProductValidator.RialPerToman).ToString("#,0", CultureInfo.InvariantCulture);
            outbox.Add(new SmsMessage(ownerMobile, NewTemplate, order.ReferenceCode, amount, business));
        }

        if (host is not null)
        {
            outbox.Add(new SmsMessage(order.Mobile, PaidTemplate, order.ReferenceCode, $"https://{host}/order/{order.AccessToken}", business));
        }
        else
        {
            logger.LogError("The buyer of order {OrderId} gets no message: the shop has no primary domain", orderId);
        }
    }

    internal async Task AddShippedAsync(Order order, CancellationToken ct)
    {
        var (business, _, _) = await DescribeShopAsync(ct);
        outbox.Add(new SmsMessage(order.Mobile, ShippedTemplate, order.ReferenceCode, order.TrackingCode, business));
    }

    private async Task<(string Business, string? OwnerMobile, string? Host)> DescribeShopAsync(CancellationToken ct)
    {
        var tenant = await tenants.FindAsync(tenantContext.TenantId!.Value, ct);
        var contact = await contacts.FindAsync(ct);
        return (contact?.BusinessName ?? tenant!.Name, contact?.NotificationMobile, tenant?.PrimaryHost);
    }
}
