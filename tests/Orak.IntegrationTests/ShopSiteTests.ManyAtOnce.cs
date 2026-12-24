using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>Work on several orders or products at once (SHOP.md §8 and §5).</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-32")]
    public async Task Prepare_SeveralOrders_LeavesTheOthersAlone()
    {
        NextNoon();
        var (paid, _, variant) = await PlacePaidOrder();
        await SellInStore(variant, "1");
        var phone = await PlaceByPhone(variant, days: 3);
        var ids = (await Orders()).Select(o => o.Id).Append(Guid.CreateVersion7()).ToList();

        (await Handle(s => s.PrepareAsync(ids, Ct))).Value.ShouldBe(1, "one is not paid and one was handed over");
        (await Orders()).Single(o => o.Id == paid.Id).Status.ShouldBe(OrderStatus.Preparing);
        (await Handle(s => s.PrepareAsync([paid.Id], Ct))).Value.ShouldBe(0);

        (await Handle(s => s.ListToShipAsync(Ct))).Value.ShouldHaveSingleItem().Id.ShouldBe(paid.Id);
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        (await Manual(s => s.RecordPaymentAsync(phone, ManualPaymentMethod.Cash, null, Ct))).IsSuccess.ShouldBeTrue();
        (await Handle(s => s.PrepareAsync([phone], Ct))).Value.ShouldBe(1);
        (await Handle(s => s.ListToShipAsync(Ct))).Value.Select(o => o.Id).ShouldBe([paid.Id, phone], "the oldest payment comes first");

        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Handle(s => s.PrepareAsync([paid.Id], Ct))).Value.ShouldBe(0);
        (await Handle(s => s.ListToShipAsync(Ct))).Value.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, false, "10", 1_000, 204_000)]
    [InlineData(true, false, "۱۰", 1, 203_500)]
    [InlineData(true, true, "12.5", 5_000, 160_000)]
    [InlineData(false, false, "7000", 10_000, 190_000)]
    [InlineData(false, true, "85000", 1, 100_000)]
    [Trait("Feature", "F-SHP-33")]
    public async Task PriceChange_ShowsTheRoundedPriceBeforeItIsStored(bool isPercent, bool isDecrease, string value, int rounding, int expected)
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Velvet");
        await AddProduct(category, "Hidden", p => p.Status = PublishStatus.Draft);
        await AddProduct(category, "Gone", p => p.Status = PublishStatus.Archived);
        await AddProduct(await AddCategory("Other"), "Linen");
        var input = new PriceChangeInput { CategoryId = category, IsPercent = isPercent, IsDecrease = isDecrease, Value = value, RoundToToman = rounding };

        var items = (await Prices(s => s.PreviewAsync(input, Ct))).Value;

        items.Select(i => (i.Name, i.OldToman, i.NewToman)).ShouldBe([("Hidden", 185_000, expected), ("Velvet", 185_000, expected)]);
        (await PriceOf("Velvet")).ShouldBe(185_000);

        // Only what is left ticked.
        (await Prices(s => s.ApplyAsync([items[1]], Ct))).IsSuccess.ShouldBeTrue();
        (await PriceOf("Velvet"), await PriceOf("Hidden"), await PriceOf("Linen")).ShouldBe((expected, 185_000, 185_000));
        (await Audits("ShopProduct.PriceChanged")).ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-SHP-33")]
    public async Task PriceChange_AfterSomebodyElseChangedOne_StoresNothing()
    {
        var category = await AddCategory("Curtain");
        var velvet = await AddProduct(category, "Velvet");
        await AddProduct(category, "Linen");
        var items = (await Prices(s => s.PreviewAsync(new() { Value = "10" }, Ct))).Value;
        await InTenant(async s =>
        {
            var products = s.GetRequiredService<ShopProductService>();
            var form = (await products.GetAsync(velvet, Ct)).Value;
            form.PriceToman = "200000";
            return await products.SaveAsync(velvet, form, Ct);
        });

        (await Prices(s => s.ApplyAsync([.. items], Ct))).Error!.Code.ShouldBe("shop.price_change.conflict");
        (await PriceOf("Velvet"), await PriceOf("Linen")).ShouldBe((200_000, 185_000));

        // A form that was open meanwhile does not bring the old price back.
        var open = (await Use<ShopProductService, Result<ShopProductInput>>(s => s.GetAsync(velvet, Ct))).Value;
        items = (await Prices(s => s.PreviewAsync(new() { Value = "10" }, Ct))).Value;
        (await Prices(s => s.ApplyAsync([.. items], Ct))).IsSuccess.ShouldBeTrue();
        (await Use<ShopProductService, Result<Guid>>(s => s.SaveAsync(velvet, open, Ct))).Error!.Code.ShouldBe("shop.product.conflict");
        (await PriceOf("Velvet")).ShouldBe(220_000);
    }

    [Fact]
    [Trait("Feature", "F-SHP-33")]
    public async Task PriceChange_WrongOrForeignOrByAnEditor_IsRefused()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        foreach (var (value, isPercent, isDecrease, code) in new[]
        {
            ("", true, false, "shop.price_change.value_invalid"),
            ("0", true, false, "shop.price_change.value_invalid"),
            ("-5", true, false, "shop.price_change.value_invalid"),
            ("1.5", false, false, "shop.price_change.value_invalid"),
            ("100", true, true, "shop.price_change.out_of_range"),
            ("185000", false, true, "shop.price_change.out_of_range"),
            ("1000000000", false, false, "shop.price_change.out_of_range"),
        })
        {
            var input = new PriceChangeInput { Value = value, IsPercent = isPercent, IsDecrease = isDecrease };
            (await Prices(s => s.PreviewAsync(input, Ct))).Error!.Code.ShouldBe(code, value);
        }

        var items = (await Prices(s => s.PreviewAsync(new() { Value = "10" }, Ct))).Value;
        (await Prices(s => s.ApplyAsync([items[0] with { NewToman = -1 }], Ct))).Error!.Code.ShouldBe("shop.price_change.out_of_range");
        await AsEditor(async () =>
        {
            (await Prices(s => s.PreviewAsync(new() { Value = "10" }, Ct))).Error!.Code.ShouldBe("identity.access.denied");
            (await Prices(s => s.ApplyAsync([.. items], Ct))).Error!.Code.ShouldBe("identity.access.denied");
        });

        var tenant = _tenant;
        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Prices(s => s.PreviewAsync(new() { Value = "10" }, Ct))).Value.ShouldBeEmpty();
        (await Prices(s => s.ApplyAsync([.. items], Ct))).Error!.Code.ShouldBe("shop.price_change.conflict");
        _tenant = tenant;
        (await PriceOf("Velvet")).ShouldBe(185_000);
    }

    [Fact]
    [Trait("Feature", "F-SHP-33")]
    public async Task Copy_IsADraftWithoutStockAndStoresNothingByItself()
    {
        var image = await AddImage();
        var original = await AddProduct(await AddCategory("Curtain"), "Velvet", p =>
        {
            (p.ImageIds, p.IsFeatured, p.SeoTitle) = ([image], true, "Buy velvet");
            p.Variants = [new() { ColorName = "Red", Stock = "10" }, new() { ColorName = "Blue", Stock = "3" }];
        });

        var copy = (await Use<ShopProductService, Result<ShopProductInput>>(s => s.GetCopyAsync(original, Ct))).Value;

        (copy.Name, copy.Slug, copy.Status, copy.IsFeatured, copy.SeoTitle, copy.PriceToman).ShouldBe(("Velvet", null, PublishStatus.Draft, false, null, "۱۸۵٬۰۰۰"));
        copy.Variants.Select(v => (v.Id, v.ColorName, v.Stock)).ShouldBe([(null, "Red", "۰"), (null, "Blue", "۰")]);
        copy.ImageIds.ShouldBe([image]);
        (await Use<ShopProductService, Result<ShopProductPage>>(s => s.ListAsync(new(), 1, Ct))).Value.TotalCount.ShouldBe(1);

        copy.Name = "Velvet light";
        (await Use<ShopProductService, Result<Guid>>(s => s.SaveAsync(null, copy, Ct))).Value.ShouldNotBe(original);
        var stored = (await Use<ShopProductService, Result<ShopProductInput>>(s => s.GetAsync(original, Ct))).Value;
        (stored.Name, stored.Variants[0].Stock).ShouldBe(("Velvet", "۱۰"));

        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Use<ShopProductService, Result<ShopProductInput>>(s => s.GetCopyAsync(original, Ct))).Error!.Code.ShouldBe("shop.product.not_found");
    }

    private Task<T> Prices<T>(Func<PriceChangeService, Task<T>> action) => Use(action);

    private async Task<decimal> PriceOf(string name)
    {
        var price = 0m;
        await Change(async db => price = await db.Set<ShopProduct>().Where(p => p.Name == name).Select(p => p.UnitPriceRial / 10).SingleAsync(Ct));
        return price;
    }
}
