using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>
/// A line in the history of a request, for the staff. When and by whom are the audit fields; nobody means the customer or
/// the system. It is never changed.
/// </summary>
internal sealed class StudioRequestEvent : Entity, ITenantOwned
{
    private StudioRequestEvent()
    {
    }

    public StudioRequestEvent(Guid requestId, StudioRequestEventKind kind, string? note = null) =>
        (RequestId, Kind, Note) = (requestId, kind, note);

    public Guid TenantId { get; private set; }

    public Guid RequestId { get; private set; }

    public StudioRequestEventKind Kind { get; private set; }

    public string? Note { get; private set; }
}
