using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>What the services refuse in a shop that sells no fabric, however the request was made (SHOP.md, "Two kinds of shop").</summary>
[Trait("Feature", "F-PLT-15")]
public sealed class GeneralShopTests(PlatformEntitiesTests.Database database)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private readonly Guid _tenant = Guid.CreateVersion7();
    private Guid _category;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (Roles.TenantOwner, Guid.CreateVersion7());
        _category = (await Run<ShopCategoryService, Result<Guid>>(s => s.SaveAsync(null, new ShopCategoryInput { Name = "Bags" }, Ct))).Value;
    }

    public ValueTask DisposeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (null, null);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Product_IsSoldByThePieceAndHasNoWidth()
    {
        var input = await Run<ShopProductService, ShopProductInput>(s => Task.FromResult(s.Start()));
        (input.SaleUnit, input.QuantityStep).ShouldBe((SaleUnit.Piece, "\u06F1"));
        (input.Name, input.CategoryId, input.PriceToman, input.WidthCm) = ("Bag", _category, "185000", "280");
        input.Variants = [new() { Stock = "10" }];

        var id = (await SaveProduct(input)).Value;

        var stored = (await Run<ShopProductService, Result<ShopProductInput>>(s => s.GetAsync(id, Ct))).Value;
        (stored.SaleUnit, stored.WidthCm).ShouldBe((SaleUnit.Piece, null));

        input.SaleUnit = SaleUnit.Metre;
        input.Name = "Ribbon";
        ShouldBeAtTheUnit(await SaveProduct(input));
        (await SaveProduct(input, Vertical.FabricShop)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Discount_ForAQuantity_CountsPiecesOnly()
    {
        var input = new DiscountInput { Kind = DiscountKind.Quantity, Name = "More", Tiers = [new() { From = "3", Percent = "10" }] };

        input.SaleUnit = SaleUnit.Metre;
        ShouldBeAtTheUnit(await SaveDiscount(input));
        (await SaveDiscount(input, Vertical.FabricShop)).IsSuccess.ShouldBeTrue();

        input.SaleUnit = await Run<DiscountService, SaleUnit>(s => Task.FromResult(s.UsualUnit));
        input.SaleUnit.ShouldBe(SaleUnit.Piece);
        (await SaveDiscount(input)).IsSuccess.ShouldBeTrue();

        // The unit is asked for in no other kind, so whatever it says does not matter.
        (await SaveDiscount(new() { Name = "Sale", Percent = "10", SaleUnit = SaleUnit.Metre })).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task LengthGuide_IsNotThere()
    {
        (await Run<LengthGuideService, Result<LengthGuideInput>>(s => s.GetAsync(Ct))).Error!.Code.ShouldBe("shop.guide.not_found");
        var input = (await Run<LengthGuideService, Result<LengthGuideInput>>(s => s.GetAsync(Ct), Vertical.FabricShop)).Value;
        (await Run<LengthGuideService, Result<LengthGuideInput>>(s => s.SaveAsync(input, Ct))).Error!.Code.ShouldBe("shop.guide.not_found");
    }

    private static void ShouldBeAtTheUnit(Result<Guid> result)
    {
        result.Error.ShouldNotBeNull().Code.ShouldBe("shop.product.unit_invalid");
        result.Error.Details.ShouldNotBeNull()[ShopProductService.ErrorField].ShouldBe("SaleUnit");
    }

    private Task<Result<Guid>> SaveProduct(ShopProductInput input, Vertical vertical = Vertical.GeneralShop) =>
        Run<ShopProductService, Result<Guid>>(s => s.SaveAsync(null, input, Ct), vertical);

    private Task<Result<Guid>> SaveDiscount(DiscountInput input, Vertical vertical = Vertical.GeneralShop) =>
        Run<DiscountService, Result<Guid>>(s => s.SaveAsync(null, input, Ct), vertical);

    /// <summary>With the kind of the site known, as a request of its panel has it.</summary>
    private async Task<T> Run<TService, T>(Func<TService, Task<T>> action, Vertical vertical = Vertical.GeneralShop)
        where TService : notnull
    {
        await using var session = database.Host.Open();
        session.Services.GetRequiredService<ITenantContextAccessor>()
            .Set(new TenantInfo(_tenant, "bags", "Bags", vertical, TenantStatus.Active, null));
        return await action(session.Services.GetRequiredService<TService>());
    }
}
