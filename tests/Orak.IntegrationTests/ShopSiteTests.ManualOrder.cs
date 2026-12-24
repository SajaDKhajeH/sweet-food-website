using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>Orders that the staff writes down (ADR-0020), and the quick change of numbers.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-26")]
    public async Task ManualOrder_InStore_IsPaidAndDeliveredAtOnceWithoutAMessage()
    {
        var variant = await AddOrderable();
        var input = new ManualOrderInput
        {
            Source = OrderSource.InStore,
            Lines = [new() { VariantId = variant, Quantity = "۲٫۳" }, new() { VariantId = variant, Quantity = "0.2", PriceToman = "100000" }],
            PaymentMethod = ManualPaymentMethod.PosTerminal,
            PaymentReference = " 123 ",
        };
        var form = Guid.CreateVersion7();

        var id = (await Manual(s => s.PlaceAsync(form, input, Ct))).Value;
        (await Manual(s => s.PlaceAsync(form, input, Ct))).Value.ShouldBe(id, "the same form makes one order");

        (await Stock(variant)).ShouldBe(7.5m);
        var file = (await Handle(s => s.GetAsync(id, Ct))).Value;
        (file.Details.Status, file.Source, file.Details.TotalToman, file.Details.FullName, file.Mobile)
            .ShouldBe((OrderStatus.Delivered, OrderSource.InStore, 445_500, string.Empty, string.Empty));
        var payment = file.Payments.ShouldHaveSingleItem();
        (payment.Gateway, payment.BankReference, payment.AmountToman, payment.IsRefundDue).ShouldBe(("PosTerminal", "123", 445_500, false));
        file.History.Select(e => e.Kind).ShouldBe([OrderEventKind.Delivered, OrderEventKind.Paid]);
        (file.CanBeCancelled, file.CanBeReturned).ShouldBe((false, true));
        (await Queue()).ShouldBeEmpty();
        (await Handle(s => s.CountAsync(Ct))).Value.NeedsAction.ShouldBe(0);
        (await Audits("Order.Placed")).ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-SHP-26")]
    public async Task ManualOrder_OnThePhone_KeepsTheStockAndIsPaidByHand()
    {
        await SaveSettings();
        await SetOwnerMobile("09129998877");
        var variant = await AddOrderable();
        var id = await PlaceByPhone(variant, days: 3);
        (await Stock(variant)).ShouldBe(8);

        // Its buyer can see it by the link and pay there, too.
        var order = (await Orders()).Single();
        (await Html($"/order/{order.AccessToken}")).ShouldContain("<form");
        site.Clock.Advance(TimeSpan.FromHours(71));
        await Reconcile();
        (await Orders()).Single().Status.ShouldBe(OrderStatus.PendingPayment);

        (await Manual(s => s.RecordPaymentAsync(id, null, null, Ct))).Error!.Code.ShouldBe("shop.order.payment_method_required");
        var results = await Task.WhenAll(Enumerable.Range(0, 3)
            .Select(_ => Manual(s => s.RecordPaymentAsync(id, ManualPaymentMethod.CardToCard, "55", Ct))));
        results.Count(r => r.IsSuccess).ShouldBe(1);

        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);
        (await Payments()).ShouldHaveSingleItem().AmountRial.ShouldBe(4_150_000);
        (await Queue()).ShouldHaveSingleItem().To.ShouldBe("09121112233", "the shop knows it already");
        (await Handle(s => s.CountAsync(Ct))).Value.ToPrepare.ShouldBe(1);
        (await Stock(variant)).ShouldBe(8);
    }

    [Fact]
    [Trait("Feature", "F-SHP-26")]
    public async Task ManualOrder_NotPaidInTime_ExpiresAndCanStillBePaidWhileThereIsStock()
    {
        var variant = await AddOrderable();
        var id = await PlaceByPhone(variant, days: 1);
        site.Clock.Advance(TimeSpan.FromHours(25));
        await Reconcile();
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Expired);
        (await Stock(variant)).ShouldBe(10);

        (await Manual(s => s.RecordPaymentAsync(id, ManualPaymentMethod.Cash, null, Ct))).IsSuccess.ShouldBeTrue();

        (await Orders()).Single().Status.ShouldBe(OrderStatus.Paid);
        (await Stock(variant)).ShouldBe(8);
    }

    [Fact]
    [Trait("Feature", "F-SHP-26")]
    public async Task ManualOrder_WithMistakes_IsRefusedAndNamesThem()
    {
        var variant = await AddOrderable();
        async Task<string[]> Fields(ManualOrderInput input)
        {
            var error = (await Manual(s => s.PlaceAsync(Guid.CreateVersion7(), input, Ct))).Error!;
            return [.. error.Others.Prepend(error).Select(e => e.Details?[ManualOrderService.ErrorField] ?? e.Code)];
        }

        (await Fields(new())).ShouldBe(["shop.order.empty"]);
        (await Fields(new() { Source = OrderSource.Site, Lines = [new() { VariantId = variant, Quantity = "1" }] })).ShouldBe(["shop.order.empty"]);
        (await Fields(new()
        {
            IsPaid = true,
            Lines =
            [
                new() { VariantId = variant, Quantity = "0" },
                new() { VariantId = variant, Quantity = "6" },
                new() { VariantId = variant, Quantity = "6", PriceToman = "x" },
                new() { VariantId = Guid.CreateVersion7(), Quantity = "1" },
            ],
        })).ShouldBe(
            [
                "Lines-0-Quantity", "Lines-2-Quantity", "Lines-2-PriceToman", "Lines-3-Quantity", "FullName", "Mobile", "Province", "City",
                "Address", "PostalCode", "ShippingMethodId", "PaymentMethod",
            ],
            ignoreOrder: true);
        (await Fields(new()
        {
            Source = OrderSource.InStore,
            PaymentMethod = ManualPaymentMethod.Cash,
            Recipient = new() { Mobile = "123" },
            Lines = [new() { VariantId = variant, Quantity = "1" }],
        })).ShouldBe(["Mobile"]);
        (await Stock(variant)).ShouldBe(10);
        (await Orders()).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Feature", "F-SHP-26")]
    public async Task ManualOrder_AnEditorCannotChangeThePriceAndNobodyPaysASiteOrderByHand()
    {
        var (site, _, variant) = await PlaceOrder();
        (await Manual(s => s.RecordPaymentAsync(site.Id, ManualPaymentMethod.Cash, null, Ct))).IsSuccess.ShouldBeFalse();
        (await Orders()).Single().Status.ShouldBe(OrderStatus.PendingPayment);

        await AsEditor(async () => (await Manual(s => s.PlaceAsync(
            Guid.CreateVersion7(),
            new()
            {
                Source = OrderSource.InStore,
                PaymentMethod = ManualPaymentMethod.Cash,
                Lines = [new() { VariantId = variant, Quantity = "1", PriceToman = "1" }],
            },
            Ct))).IsSuccess.ShouldBeTrue());
        (await Orders()).Single(o => o.Source == OrderSource.InStore).TotalRial.ShouldBe(1_850_000);
    }

    [Fact]
    [Trait("Feature", "F-SHP-26")]
    public async Task ManualOrder_OffersOwnGoodsOnlyAndRefusesForeignOnes()
    {
        var variant = await AddOrderable();
        (await Manual(s => s.SearchAsync("vel", Ct))).Value.ShouldHaveSingleItem().VariantId.ShouldBe(variant);
        (await Manual(s => s.SearchAsync("silk", Ct))).Value.ShouldBeEmpty();
        var id = await PlaceByPhone(variant, days: 1);

        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Manual(s => s.SearchAsync(null, Ct))).Value.ShouldBeEmpty();
        (await Manual(s => s.RecordPaymentAsync(id, ManualPaymentMethod.Cash, null, Ct))).IsSuccess.ShouldBeFalse();
        (await Manual(s => s.PlaceAsync(
            Guid.CreateVersion7(),
            new()
            {
                Source = OrderSource.InStore,
                PaymentMethod = ManualPaymentMethod.Cash,
                Lines = [new() { VariantId = variant, Quantity = "1" }],
            },
            Ct))).Error!.Code.ShouldBe("shop.order.stock_gone");
    }

    [Fact]
    [Trait("Feature", "F-SHP-28")]
    public async Task QuickEdit_PriceAndStock_AreSavedLikeTheFormAndRecorded()
    {
        var product = await AddProduct(await AddCategory("Curtain"), "Velvet");
        var variant = await Variant("velvet");
        var seen = (await Use<ShopProductService, Orak.SharedKernel.Results.Result<ShopProductInput>>(s => s.GetAsync(product, Ct))).Value;

        // Two are sold while the dialog is open.
        await Manual(s => s.PlaceAsync(
            Guid.CreateVersion7(),
            new() { Source = OrderSource.InStore, PaymentMethod = ManualPaymentMethod.Cash, Lines = [new() { VariantId = variant, Quantity = "2" }] },
            Ct));
        seen.PriceToman = "۲۰۰٬۰۰۰";
        seen.Variants[0].Stock = "15";
        (await Use<ShopProductService, Orak.SharedKernel.Results.Result<Guid>>(s => s.SaveAsync(product, seen, Ct))).IsSuccess.ShouldBeTrue();

        (await Stock(variant)).ShouldBe(13);
        (await Html("/shop/p/velvet")).ShouldContain("۲۰۰٬۰۰۰ تومان / متر");
        (await Audits("ShopProduct.PriceChanged")).ShouldBe(1);
    }

    private async Task<Guid> PlaceByPhone(Guid variant, int days)
    {
        var shipping = (await Manual(s => s.ListShippingAsync(Ct))).Value.Single();
        return (await Manual(s => s.PlaceAsync(
            Guid.CreateVersion7(),
            new()
            {
                Lines = [new() { VariantId = variant, Quantity = "2" }],
                Recipient = new()
                {
                    FullName = "Reza",
                    Mobile = "09121112233",
                    Province = "فارس",
                    City = "Shiraz",
                    Address = "Street 1",
                    PostalCode = "7123456789",
                },
                ShippingMethodId = shipping.Id,
                ReservedDays = days,
            },
            Ct))).Value;
    }

    private Task<T> Manual<T>(Func<ManualOrderService, Task<T>> action) => Use(action);
}
