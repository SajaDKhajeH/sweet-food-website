using Orak.Modules.Content.Services;
using Orak.Modules.Forms.Services;
using Orak.Modules.Studio.Domain;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Services;

/// <summary>
/// The SMS about a request (STUDIO.md §8). They are staged in the unit of work of the change, so each is sent once and
/// only if the change was saved.
/// </summary>
public sealed class StudioMessages(Outbox outbox, IOwnerContactReader contacts, ITenantDirectory tenants, ITenantContext tenantContext)
{
    public const string NewTemplate = "orak-studio-request";
    public const string ReceivedTemplate = "orak-studio-received";
    public const string LinkTemplate = "orak-studio-link";
    public const string AssignedTemplate = "orak-studio-assigned";

    /// <summary>The address of a link for the customer; null while the studio has no domain.</summary>
    internal async Task<string?> AddressOfAsync(string token, CancellationToken ct) =>
        (await tenants.FindAsync(tenantContext.TenantId!.Value, ct))?.PrimaryHost is { } host ? $"https://{host}{StudioPath.Viewing}{token}" : null;

    internal async Task AddNewAsync(StudioRequest request, bool notifiesCustomer, CancellationToken ct)
    {
        var contact = await contacts.FindAsync(ct);
        var business = contact?.BusinessName ?? tenantContext.Tenant!.Name;

        // Without anything about the customer.
        foreach (var mobile in contact?.NotificationMobiles ?? [])
        {
            outbox.Add(new SmsMessage(mobile, NewTemplate, request.ReferenceCode, Name: business), request.Id);
        }

        if (notifiesCustomer)
        {
            outbox.Add(new SmsMessage(request.Mobile, ReceivedTemplate, request.ReferenceCode, Name: business), request.Id);
        }
    }

    internal async Task AddLinkAsync(StudioRequest request, string address, CancellationToken ct) =>
        outbox.Add(new SmsMessage(request.Mobile, LinkTemplate, request.ReferenceCode, address, await BusinessAsync(ct)), request.Id);

    internal async Task AddAssignedAsync(StudioRequest request, string mobile, CancellationToken ct) =>
        outbox.Add(new SmsMessage(mobile, AssignedTemplate, request.ReferenceCode, Name: await BusinessAsync(ct)), request.Id);

    internal async Task<IReadOnlyList<StudioMessage>> ListAsync(Guid requestId, CancellationToken ct) =>
    [
        .. (await outbox.ListAsync(requestId, ct)).Select(m => new StudioMessage(
            m.Id,
            m.Template switch
            {
                NewTemplate => StudioMessageKind.NewToStaff,
                ReceivedTemplate => StudioMessageKind.Received,
                AssignedTemplate => StudioMessageKind.Assigned,
                _ => StudioMessageKind.Link,
            },
            m.To,
            m.Status,
            m.CreatedAt,
            m.SentAt,
            m.CanBeRetried)),
    ];

    internal Task<bool> TryRetryAsync(Guid messageId, Guid requestId, CancellationToken ct) => outbox.TryRetryAsync(messageId, requestId, ct);

    /// <summary>
    /// Sends what the customer did not get yet to the corrected number, except links: those are bound to the old one, so
    /// they are not sent at all.
    /// </summary>
    internal async Task RedirectAsync(Guid requestId, string mobile, CancellationToken ct)
    {
        await outbox.RedirectAsync(requestId, ReceivedTemplate, mobile, ct);
        await outbox.DropAsync(requestId, LinkTemplate, ct);
    }

    internal Task DeleteAsync(Guid requestId, CancellationToken ct) => outbox.DeleteAsync(requestId, ct);

    private async Task<string> BusinessAsync(CancellationToken ct) => (await contacts.FindAsync(ct))?.BusinessName ?? tenantContext.Tenant!.Name;
}
