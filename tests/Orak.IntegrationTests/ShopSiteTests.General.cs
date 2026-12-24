using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>The site of a shop that sells no fabric: everything of a shop, and no word of fabric.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-PLT-15")]
    public async Task GeneralShop_SellsAndIsPaid_WithoutAWordOfFabric()
    {
        (_address, _tenant) = await AddTenant(Vertical.GeneralShop);
        await EnableOrdering();
        await InTenant(s => s.GetRequiredService<ShippingMethodService>()
            .SaveAsync(null, new ShippingMethodInput { Name = "Post", PriceToman = "45000" }, Ct));
        await AddProduct(await AddCategory("Bags"), "Bag", p =>
        {
            p.SaleUnit = SaleUnit.Piece;
            p.QuantityStep = "1";
            p.Composition = "Cotton";
            p.Variants = [new() { ColorName = "Red", ColorHex = "#8b0000", Stock = "10" }];
        });
        var bag = await Variant("bag", "Red");
        var cart = $"{bag:N}-2";

        var form = await OpenCheckout(cart);
        string[] pages = [await Html("/"), await Html("/shop"), await Html("/shop/p/bag"), await Read("/cart", cart), form.Html];
        foreach (var page in pages)
        {
            FabricWord().Matches(page).ShouldBeEmpty();
            page.ShouldNotContain("tape.js");
            page.ShouldNotContain("length-guide");
        }

        pages[2].ShouldContain("تومان / عدد");
        IsAtGateway(await SendCheckout(form, cart)).ShouldBeTrue();
        var order = (await Orders()).ShouldHaveSingleItem();
        (await Stock(bag)).ShouldBe(8);

        // The buyer never comes back from the bank: the job has to find this shop too.
        Gateway.Decide((await Payments()).Single().GatewayReference!, PaymentOutcome.Succeeded);
        site.Clock.Advance(TimeSpan.FromHours(1));
        await Reconcile();
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);
        FabricWord().Matches(await Html($"/order/{order.AccessToken}")).ShouldBeEmpty();
    }

    // The word for a metre is also the end of the one for "less".
    [GeneratedRegex("پارچه|(?<!ک)متر")]
    private static partial Regex FabricWord();
}
