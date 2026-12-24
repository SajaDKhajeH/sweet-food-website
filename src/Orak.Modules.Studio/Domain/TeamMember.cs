using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>Somebody of the studio, for the page about it. Has nothing to do with an account of the CMS.</summary>
internal sealed class TeamMember : Entity, ITenantOwned, IPlaced
{
    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>What they do.</summary>
    public string? Role { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? PhotoMediaId { get; private set; }

    public bool IsShown { get; private set; }

    public int SortOrder { get; private set; }

    public string Label => Name;

    internal void Apply(string name, string? role, Guid? photoMediaId, bool isShown) =>
        (Name, Role, PhotoMediaId, IsShown) = (name, role, photoMediaId, isShown);

    public void PlaceAt(int sortOrder) => SortOrder = sortOrder;
}
