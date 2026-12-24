using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.StarterContent;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>Starter content of a shop (SHOP.md §8); grows with the entities of the module.</summary>
internal sealed class ShopVerticalTemplate(OrakDbContext db) : IVerticalTemplate
{
    public VerticalModule Module => VerticalModule.Shop;

    public Task SeedAsync(VerticalDefinition vertical, CancellationToken cancellationToken)
    {
        db.Add(new ShopSettings());

        var shipping = ShippingMethodStarter.Read();
        var method = new ShippingMethod();
        method.Apply(new ShippingMethodValues(
            shipping.Name, shipping.Description, PriceRial: 0, IsPaidToCarrier: true, IsActive: false));
        method.PlaceAt(1);
        db.Add(method);

        var order = 0;
        foreach (var starter in StorePageStarter.ReadAll(vertical.HasModule(VerticalModule.Fabric), vertical.HasModule(VerticalModule.Clothing)))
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
