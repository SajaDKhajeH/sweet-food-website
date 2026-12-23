using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>
/// The numbers behind "how much do I need?" on the page of a product. At most one row per tenant; without it the first
/// numbers count (<see cref="Services.LengthGuideNumbers.First"/>).
/// </summary>
internal sealed class LengthGuide : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    /// <summary>While false, no buyer sees the guide.</summary>
    public bool IsShown { get; private set; }

    /// <summary>A <see cref="Services.LengthGuideNumbers"/>.</summary>
    public string NumbersJson { get; private set; } = "{}";

    public byte[] RowVersion { get; private set; } = [];

    internal void Apply(bool isShown, string numbersJson)
    {
        IsShown = isShown;
        NumbersJson = numbersJson;
    }
}
