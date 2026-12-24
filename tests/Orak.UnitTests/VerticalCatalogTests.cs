using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Platform;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.UnitTests;

[Trait("Feature", "F-PLT-08")]
public sealed class VerticalCatalogTests
{
    private static readonly IVerticalCatalog Catalog = new ServiceCollection()
        .AddPlatformModule()
        .BuildServiceProvider()
        .GetRequiredService<IVerticalCatalog>();

    [Theory]
    [InlineData(Vertical.Bakery, VerticalModule.Bakery)]
    [InlineData(Vertical.CookingTeacher, VerticalModule.CookingTeacher)]
    [InlineData(Vertical.FabricShop, VerticalModule.Shop, VerticalModule.Fabric)]
    [InlineData(Vertical.Studio, VerticalModule.Studio)]
    [InlineData(Vertical.GeneralShop, VerticalModule.Shop)]
    [InlineData(Vertical.ClothingShop, VerticalModule.Shop, VerticalModule.Clothing)]
    public void Get_EveryVertical_HasCoreItsOwnModulesAndATheme(Vertical vertical, params VerticalModule[] own)
    {
        var definition = Catalog.Get(vertical);

        definition.Vertical.ShouldBe(vertical);
        definition.Modules.ShouldBe([VerticalModule.Core, .. own], ignoreOrder: true);
        definition.ThemeIds.ShouldContain("orak-base");
    }

    // The jobs of a module look for its tenants with this: a shop left out would wait for its payments for ever.
    [Fact]
    [Trait("Feature", "F-PLT-15")]
    public void ListWith_Module_NamesEveryVerticalThatHasIt()
    {
        Catalog.ListWith(VerticalModule.Core).ShouldBe(Enum.GetValues<Vertical>(), ignoreOrder: true);
        Catalog.ListWith(VerticalModule.Shop).ShouldBe([Vertical.FabricShop, Vertical.GeneralShop, Vertical.ClothingShop], ignoreOrder: true);
        Catalog.ListWith(VerticalModule.Fabric).ShouldBe([Vertical.FabricShop]);
        Catalog.ListWith(VerticalModule.Clothing).ShouldBe([Vertical.ClothingShop]);
        Catalog.ListWith(VerticalModule.Studio).ShouldBe([Vertical.Studio]);
    }

    [Theory]
    [Trait("Feature", "F-PLT-15")]
    [InlineData("/shop/length-guide", false)]
    [InlineData("/SHOP/Length-Guide/", false)]
    [InlineData("/shop/length-guide?x=1", false)]
    [InlineData("/shop/length-guides", true)]
    [InlineData("/shop", true)]
    [InlineData("/shop/products", true)]
    [InlineData("/studio/requests", false)]
    public void AllowsCmsPath_ShopWithoutFabric_HasEverythingOfAShopButTheFabric(string path, bool isAllowed)
    {
        Catalog.Get(Vertical.GeneralShop).AllowsCmsPath(path).ShouldBe(isAllowed);
        Catalog.Get(Vertical.FabricShop).AllowsCmsPath(path).ShouldBe(!path.StartsWith("/studio", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Feature", "F-PLT-17")]
    public void AllowsCmsPath_SizeCharts_OnlyInAShopForClothes()
    {
        Enum.GetValues<Vertical>().Where(v => Catalog.Get(v).AllowsCmsPath("/shop/size-charts/new")).ShouldBe([Vertical.ClothingShop]);
        Catalog.Get(Vertical.ClothingShop).AllowsCmsPath("/shop/length-guide").ShouldBeFalse();
        Catalog.Get(Vertical.ClothingShop).AllowsCmsPath("/shop/products").ShouldBeTrue();
    }

    [Theory]
    [Trait("Feature", "F-PLT-15")]
    [InlineData("/shop/p/bag")]
    [InlineData("/cart")]
    [InlineData("/checkout/return")]
    [InlineData("/order/abc")]
    [InlineData("/account")]
    public void AllowsPublicPath_EveryShop_HasTheSamePages(string path)
    {
        Catalog.Get(Vertical.ClothingShop).AllowsPublicPath(path).ShouldBeTrue();
        Catalog.Get(Vertical.GeneralShop).AllowsPublicPath(path).ShouldBeTrue();
        Catalog.Get(Vertical.FabricShop).AllowsPublicPath(path).ShouldBeTrue();
    }

    [Fact]
    public void Get_UndefinedVertical_Throws() =>
        Should.Throw<ArgumentOutOfRangeException>(() => Catalog.Get((Vertical)0));

    // Blocks are gated by their required module (BLOCK-SYSTEM.md §1).
    [Theory]
    [InlineData(Vertical.Bakery, VerticalModule.CookingTeacher)]
    [InlineData(Vertical.CookingTeacher, VerticalModule.Bakery)]
    public void HasModule_ModuleOfTheOtherVertical_IsFalse(Vertical vertical, VerticalModule other) =>
        Catalog.Get(vertical).HasModule(other).ShouldBeFalse();

    [Theory]
    [InlineData(Vertical.Bakery, Vertical.CookingTeacher, "/products")]
    [InlineData(Vertical.Bakery, Vertical.CookingTeacher, "/products/cake")]
    [InlineData(Vertical.Bakery, Vertical.CookingTeacher, "/PRODUCTS")]
    [InlineData(Vertical.Bakery, Vertical.CookingTeacher, "/products?category=cake")]
    [InlineData(Vertical.Bakery, Vertical.CookingTeacher, "/branches")]
    [InlineData(Vertical.Bakery, Vertical.CookingTeacher, "/cake-request")]
    [InlineData(Vertical.Bakery, Vertical.CookingTeacher, "/order-request")]
    [InlineData(Vertical.CookingTeacher, Vertical.Bakery, "/instructor")]
    [InlineData(Vertical.CookingTeacher, Vertical.Bakery, "/courses/bread")]
    [InlineData(Vertical.CookingTeacher, Vertical.Bakery, "/course-registration")]
    [InlineData(Vertical.FabricShop, Vertical.Bakery, "/shop/p/cotton")]
    [InlineData(Vertical.FabricShop, Vertical.Bakery, "/p/terms")]
    [InlineData(Vertical.FabricShop, Vertical.CookingTeacher, "/cart")]
    [InlineData(Vertical.FabricShop, Vertical.CookingTeacher, "/checkout/return")]
    [InlineData(Vertical.FabricShop, Vertical.Bakery, "/order/abc")]
    [InlineData(Vertical.Bakery, Vertical.FabricShop, "/products")]
    [InlineData(Vertical.Studio, Vertical.FabricShop, "/services/wedding")]
    [InlineData(Vertical.Studio, Vertical.FabricShop, "/portfolio")]
    [InlineData(Vertical.Studio, Vertical.Bakery, "/request/sent")]
    [InlineData(Vertical.Studio, Vertical.FabricShop, "/v/abc")]
    [InlineData(Vertical.Studio, Vertical.FabricShop, "/film/abc")]
    [InlineData(Vertical.FabricShop, Vertical.Studio, "/cart")]
    public void AllowsPublicPath_ModuleRoute_OnlyForItsVertical(Vertical owner, Vertical other, string path)
    {
        Catalog.Get(owner).AllowsPublicPath(path).ShouldBeTrue();
        Catalog.Get(other).AllowsPublicPath(path).ShouldBeFalse();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("")]
    [InlineData("/about")]
    [InlineData("/products-story")]
    [InlineData("/about/products")]
    [InlineData("/sitemap.xml")]
    public void AllowsPublicPath_PageOrCoreRoute_ForEveryVertical(string path)
    {
        foreach (var vertical in Enum.GetValues<Vertical>())
        {
            Catalog.Get(vertical).AllowsPublicPath(path).ShouldBeTrue();
        }
    }

    [Theory]
    [InlineData(Vertical.Bakery, Vertical.CookingTeacher, "/bakery/products")]
    [InlineData(Vertical.CookingTeacher, Vertical.Bakery, "/cooking/courses")]
    [InlineData(Vertical.FabricShop, Vertical.Bakery, "/shop/orders")]
    [InlineData(Vertical.FabricShop, Vertical.Studio, "/shop/orders")]
    [InlineData(Vertical.Studio, Vertical.FabricShop, "/studio/requests")]
    public void AllowsCmsPath_ModuleScreen_OnlyForItsVertical(Vertical owner, Vertical other, string path)
    {
        Catalog.Get(owner).AllowsCmsPath(path).ShouldBeTrue();
        Catalog.Get(other).AllowsCmsPath(path).ShouldBeFalse();
        Catalog.Get(other).AllowsCmsPath("/pages").ShouldBeTrue();
    }

    [Fact]
    public void ThemeIds_BakeryTheme_OnlyForBakery()
    {
        Catalog.Get(Vertical.Bakery).ThemeIds.ShouldBe(["orak-bakery", "orak-base"]);
        Catalog.Get(Vertical.CookingTeacher).ThemeIds.ShouldBe(["orak-base"]);
        Catalog.Get(Vertical.FabricShop).ThemeIds.ShouldBe(["orak-base"]);
        Catalog.Get(Vertical.Studio).ThemeIds.ShouldBe(["orak-base"]);
        Catalog.Get(Vertical.GeneralShop).ThemeIds.ShouldBe(["orak-base"]);
        Catalog.Get(Vertical.ClothingShop).ThemeIds.ShouldBe(["orak-base"]);
    }
}
