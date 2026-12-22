using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.StarterContent;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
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

        var order = 0;
        foreach (var starter in StorePageStarter.ReadAll())
        {
            var page = new StorePage();
            page.Apply(new StorePageValues(
                starter.Title, starter.Slug, starter.Body, ShowInFooter: true, PublishStatus.Draft, SeoTitle: null, SeoDescription: null));
            page.PlaceAt(++order);
            db.Add(page);
        }

        return Task.CompletedTask;
    }
}
