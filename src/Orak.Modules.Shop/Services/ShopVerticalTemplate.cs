using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>Starter content of a shop (SHOP.md §8); grows with the entities of the module.</summary>
internal sealed class ShopVerticalTemplate(OrakDbContext db) : IVerticalTemplate
{
    public Vertical Vertical => Vertical.Shop;

    public Task SeedAsync(CancellationToken cancellationToken)
    {
        db.Add(new ShopSettings());
        return Task.CompletedTask;
    }
}
