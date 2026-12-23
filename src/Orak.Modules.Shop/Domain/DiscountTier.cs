using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>A step of a <see cref="DiscountKind.Quantity"/> discount.</summary>
internal sealed class DiscountTier : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public Guid DiscountId { get; private set; }

    /// <summary>The smallest quantity of a line that gets it.</summary>
    public decimal FromQuantity { get; private set; }

    public decimal Percent { get; private set; }

    public static DiscountTier Of(decimal fromQuantity, decimal percent) => new() { FromQuantity = fromQuantity, Percent = percent };
}
