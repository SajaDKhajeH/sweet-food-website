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

    [Fact]
    public void Get_EveryVertical_HasCoreItsOwnModuleAndATheme()
    {
        foreach (var vertical in Enum.GetValues<Vertical>())
        {
            var definition = Catalog.Get(vertical);

            definition.Vertical.ShouldBe(vertical);
            definition.Modules.ShouldBe([VerticalModule.Core, Enum.Parse<VerticalModule>(vertical.ToString())], ignoreOrder: true);
            definition.ThemeIds.ShouldContain("orak-base");
        }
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
    [InlineData(Vertical.Shop, Vertical.Bakery, "/shop/p/cotton")]
    [InlineData(Vertical.Shop, Vertical.Bakery, "/p/terms")]
    [InlineData(Vertical.Shop, Vertical.CookingTeacher, "/cart")]
    [InlineData(Vertical.Shop, Vertical.CookingTeacher, "/checkout/return")]
    [InlineData(Vertical.Shop, Vertical.Bakery, "/order/abc")]
    [InlineData(Vertical.Bakery, Vertical.Shop, "/products")]
    [InlineData(Vertical.Studio, Vertical.Shop, "/services/wedding")]
    [InlineData(Vertical.Studio, Vertical.Shop, "/portfolio")]
    [InlineData(Vertical.Studio, Vertical.Bakery, "/request/sent")]
    [InlineData(Vertical.Studio, Vertical.Shop, "/v/abc")]
    [InlineData(Vertical.Studio, Vertical.Shop, "/film/abc")]
    [InlineData(Vertical.Shop, Vertical.Studio, "/cart")]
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
    [InlineData(Vertical.Shop, Vertical.Bakery, "/shop/orders")]
    [InlineData(Vertical.Shop, Vertical.Studio, "/shop/orders")]
    [InlineData(Vertical.Studio, Vertical.Shop, "/studio/requests")]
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
        Catalog.Get(Vertical.Shop).ThemeIds.ShouldBe(["orak-base"]);
        Catalog.Get(Vertical.Studio).ThemeIds.ShouldBe(["orak-base"]);
    }
}
