using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>A category or a product that a discount is for: exactly one of the two.</summary>
internal sealed class DiscountTarget : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public Guid DiscountId { get; private set; }

    public Guid? CategoryId { get; private set; }

    public Guid? ProductId { get; private set; }

    public static DiscountTarget Category(Guid id) => new() { CategoryId = id };

    public static DiscountTarget Product(Guid id) => new() { ProductId = id };
}
