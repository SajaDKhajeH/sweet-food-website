using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Reports;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>The reports beside the money, and the buyers (SHOP.md §11 and §12).</summary>
public sealed partial class ShopSiteTests
{
    private ReportRange OnlyToday => ReportRange.Of(ReportPeriod.Today, Today);

    [Fact]
    [Trait("Feature", "F-SHP-30")]
    public async Task BestSellers_AreNetOfReturnsAndGroupedAsAsked()
    {
        NextNoon();
        var velvet = await AddOrderable();
        var linen = await AddColour("Linen");
        await SellInStore(velvet, "4");
        await SellInStore(linen, "2");
        await SellInStore(linen, "1");
        var sold = (await Orders()).Single(o => o.Lines.Single().VariantId == velvet);
        await ReturnGoods(sold.Id, "3", "555000");

        var products = await Best(BestSellerGroup.Product);
        products.Select(i => (i.Name, i.Metres, i.AmountToman, i.Share)).ShouldBe([("Linen", 3, 555_000, 75), ("Velvet", 1, 185_000, 25)]);
        (await Best(BestSellerGroup.Color)).Count.ShouldBe(2);
        (await Best(BestSellerGroup.Category)).Select(i => (i.ProductId, i.Name)).ShouldBe([(null, "Category of Linen"), (null, "Category of Velvet")]);
        (await Best(BestSellerGroup.Product, byQuantity: true))[0].Name.ShouldBe("Linen");

        async Task<IReadOnlyList<BestSellersItem>> Best(BestSellerGroup group, bool byQuantity = false) =>
            (await Use<BestSellersReportService, Result<IReadOnlyList<BestSellersItem>>>(s => s.GetAsync(OnlyToday, group, byQuantity, Ct))).Value;
    }

    [Fact]
    [Trait("Feature", "F-SHP-30")]
    public async Task StockTurn_SaysHowLongItLastsAndWhatNobodyBuys()
    {
        NextNoon();
        var velvet = await AddOrderable();
        await AddColour("Linen");

        // On the shelf for longer than the report looks back.
        site.Clock.Advance(TimeSpan.FromDays(40));
        await SellInStore(velvet, "4");
        await AddColour("Silk");

        var report = await Turn();
        var selling = report.Selling.ShouldHaveSingleItem();
        (selling.ProductName, selling.Stock, selling.Sold, selling.DaysLeft).ShouldBe(("Velvet", 6, 4, 45));

        // The new one had no time yet.
        report.Unsold.ShouldHaveSingleItem().ProductName.ShouldBe("Linen");
        report.UnsoldValueToman.ShouldBe(1_850_000);

        await AsEditor(async () =>
        {
            var seen = await Turn();
            seen.UnsoldValueToman.ShouldBeNull();
            seen.Unsold.ShouldAllBe(i => i.ValueToman == null);
        });

        async Task<StockTurnReport> Turn() => (await Use<StockTurnReportService, Result<StockTurnReport>>(s => s.GetAsync(30, Ct))).Value;
    }

    [Fact]
    [Trait("Feature", "F-SHP-30")]
    public async Task Unfinished_SaysWhatBecameOfEveryOrder()
    {
        NextNoon();
        var (paid, _, variant) = await PlacePaidOrder();
        await PlaceByPhone(variant, days: 1);
        await PlaceByPhone(variant, days: 1);
        var unpaid = (await Orders()).First(o => o.Status == OrderStatus.PendingPayment);
        (await Handle(s => s.CancelAsync(unpaid.Id, OrderCancelReason.BuyerRequest, Ct))).IsSuccess.ShouldBeTrue();

        var report = (await Use<UnfinishedReportService, Result<UnfinishedReport>>(s => s.GetAsync(OnlyToday, Ct))).Value;
        report.Placed.ShouldBe(3);
        report.Outcomes.ShouldBe([(OrderOutcome.Sold, 1, 185_000), (OrderOutcome.Waiting, 1, 370_000), (OrderOutcome.CancelledUnpaid, 1, 370_000)]);
        report.Reasons.ShouldBe([(OrderCancelReason.BuyerRequest, 1, 370_000)]);

        (await Handle(s => s.CancelAsync(paid.Id, OrderCancelReason.OutOfStock, Ct))).IsSuccess.ShouldBeTrue();
        report = (await Use<UnfinishedReportService, Result<UnfinishedReport>>(s => s.GetAsync(OnlyToday, Ct))).Value;
        report.Outcomes.ShouldContain((OrderOutcome.CancelledPaid, 1, 185_000));
        report.Reasons.Count.ShouldBe(2);
    }

    [Fact]
    [Trait("Feature", "F-SHP-30")]
    public async Task Places_CountOrdersGoodsAndShipping()
    {
        NextNoon();
        var (_, _, variant) = await PlacePaidOrder();
        await SellInStore(variant, "2");

        var report = (await Use<PlacesReportService, Result<PlacesReport>>(s => s.GetAsync(OnlyToday, Ct))).Value;
        report.Provinces.ShouldBe([new(string.Empty, null, 1, 370_000, 0), new("Gilan", null, 1, 185_000, 45_000)]);
        report.Cities.ShouldContain(new PlacesReportItem("Rasht", "Gilan", 1, 185_000, 45_000));
        report.Methods.ShouldContain(new PlacesReportItem("Post", null, 1, 185_000, 45_000));
        report.ShippingToman.ShouldBe(45_000);
    }

    [Fact]
    [Trait("Feature", "F-SHP-30")]
    public async Task ShippingSpeed_MeasuresFromThePaymentAndShowsWhatIsLate()
    {
        NextNoon();
        var (first, _, variant) = await PlacePaidOrder();
        await SellInStore(variant, "1");
        site.Clock.Advance(TimeSpan.FromDays(3));

        var before = await Speed();
        before.Average.ShouldBeNull();
        before.Waiting.ShouldHaveSingleItem().Id.ShouldBe(first.Id);

        (await Handle(s => s.AdvanceAsync(first.Id, OrderStatus.Preparing, null, Ct))).IsSuccess.ShouldBeTrue();
        (await Handle(s => s.AdvanceAsync(first.Id, OrderStatus.Shipped, "TR-5", Ct))).IsSuccess.ShouldBeTrue();
        await AsEditor(async () =>
        {
            var after = await Speed();
            (after.Shipped, after.Waiting.Count).ShouldBe((1, 0));
            after.Average!.Value.TotalDays.ShouldBe(3, 0.01);
            after.ByDays.Sum().ShouldBe(1);
        });

        async Task<ShippingSpeedReport> Speed() =>
            (await Use<ShippingSpeedReportService, Result<ShippingSpeedReport>>(s => s.GetAsync(OnlyToday, Ct))).Value;
    }

    [Fact]
    [Trait("Feature", "F-SHP-30")]
    [Trait("Feature", "F-SHP-35")]
    public async Task Buyers_AreKnownByTheirNumberAndCountedOnce()
    {
        NextNoon();
        var (first, _, variant) = await PlacePaidOrder();
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        await SellInStore(variant, "1");
        var phone = await PlaceByPhone(variant, days: 3);
        (await Listed(new())).TotalCount.ShouldBe(1, "one is not paid and one left no number");

        NextNoon();
        (await Manual(s => s.RecordPaymentAsync(phone, ManualPaymentMethod.Cash, null, Ct))).IsSuccess.ShouldBeTrue();
        await ChangeMobile(phone, first.Mobile);
        var report = (await Use<BuyersReportService, Result<BuyersReport>>(s => s.GetAsync(OnlyToday, Ct))).Value;
        (report.New, report.Returning, report.ReturningToman).ShouldBe((0, 1, 370_000));

        var buyer = (await Listed(new(first.Mobile))).Items.ShouldHaveSingleItem();
        (buyer.LastOrderId, buyer.Orders, buyer.GoodsToman).ShouldBe((phone, 2, 555_000));
        (await Listed(new("Nobody"))).TotalCount.ShouldBe(0);
        (await Listed(new(OnlyQuiet: true))).TotalCount.ShouldBe(0);
        (await Handle(s => s.GetAsync(phone, Ct))).Value.EarlierPurchases.ShouldBe(1);

        var file = (await Buyer(first.Id)).Value;
        (file.Purchases, file.GoodsToman, file.TotalOrders).ShouldBe((2, 555_000, 2));
        file.Orders.Select(o => o.Id).ShouldBe([phone, first.Id]);

        site.Clock.Advance(TimeSpan.FromDays(BuyerFileService.QuietAfterDays + 1));
        (await Listed(new(OnlyQuiet: true))).TotalCount.ShouldBe(1);

        await AsEditor(async () =>
        {
            (await Buyer(first.Id)).Error!.Code.ShouldBe("identity.access.denied");
            (await Use<BuyerFileService, Result<BuyerPage>>(s => s.ListAsync(new(), 1, Ct))).Error!.Code.ShouldBe("identity.access.denied");

            // How often somebody bought helps to pack the order, so the staff sees the number of orders alone.
            (await Handle(s => s.GetAsync(phone, Ct))).Value.EarlierPurchases.ShouldBe(1);
        });

        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Buyer(first.Id)).IsSuccess.ShouldBeFalse();
        (await Listed(new())).TotalCount.ShouldBe(0);

        Task<Result<BuyerFile>> Buyer(Guid order) => Use<BuyerFileService, Result<BuyerFile>>(s => s.GetAsync(order, Ct));

        async Task<BuyerPage> Listed(BuyerFilter filter) =>
            (await Use<BuyerFileService, Result<BuyerPage>>(s => s.ListAsync(filter, 1, Ct))).Value;

        async Task ChangeMobile(Guid order, string mobile) => (await Handle(s => s.ChangeRecipientAsync(
            order,
            new() { FullName = "Sara", Mobile = mobile, Province = "فارس", City = "Shiraz", Address = "Street 1", PostalCode = "7123456789" },
            Ct))).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Feature", "F-SHP-30")]
    [Trait("Feature", "F-SHP-31")]
    public async Task MoneyReportsAndFiles_AreClosedForAnEditor()
    {
        NextNoon();
        await PlacePaidOrder();
        await AsEditor(async () =>
        {
            string?[] codes =
            [
                (await Use<BestSellersReportService, Result<IReadOnlyList<BestSellersItem>>>(s => s.GetAsync(OnlyToday, BestSellerGroup.Product, false, Ct))).Error?.Code,
                (await Use<UnfinishedReportService, Result<UnfinishedReport>>(s => s.GetAsync(OnlyToday, Ct))).Error?.Code,
                (await Use<PlacesReportService, Result<PlacesReport>>(s => s.GetAsync(OnlyToday, Ct))).Error?.Code,
                (await Use<BuyersReportService, Result<BuyersReport>>(s => s.GetAsync(OnlyToday, Ct))).Error?.Code,
                (await Use<SalesReportService, Result<IReadOnlyList<SaleLine>>>(s => s.ListLinesAsync(OnlyToday, Ct))).Error?.Code,
                (await Use<ShopExportService, Result<IReadOnlyList<ExportedOrder>>>(s => s.ListOrdersAsync(new(), Ct))).Error?.Code,
                (await Use<ShopExportService, Result<IReadOnlyList<ExportedStock>>>(s => s.ListStockAsync(Ct))).Error?.Code,
                (await Use<ShopExportService, Result>(s => s.RecordAsync("orders", 1, Ct))).Error?.Code,
            ];
            codes.ShouldAllBe(c => c == "identity.access.denied");
        });
        (await Audits("Export.Downloaded")).ShouldBe(0);

        // The file has the filter of the list, and nothing of another shop.
        (await Exported(new(Queue: OrderQueue.Shipped))).ShouldBeEmpty();
        var order = (await Exported(new())).ShouldHaveSingleItem();
        (order.GoodsToman, order.ShippingToman, order.Order.TotalToman, order.Lines.Count).ShouldBe((185_000, 45_000, 230_000, 1));
        (await Use<ShopExportService, Result<IReadOnlyList<ExportedStock>>>(s => s.ListStockAsync(Ct))).Value
            .ShouldHaveSingleItem().Stock.ShouldBe(9);
        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Exported(new())).ShouldBeEmpty();

        async Task<IReadOnlyList<ExportedOrder>> Exported(OrderFilter filter) =>
            (await Use<ShopExportService, Result<IReadOnlyList<ExportedOrder>>>(s => s.ListOrdersAsync(filter, Ct))).Value;
    }

    private async Task ReturnGoods(Guid order, string quantity, string amount)
    {
        var input = (await Returns(s => s.StartAsync(order, Ct))).Value.Input;
        input.Reason = OrderReturnReason.Defective;
        (input.Lines[0].Quantity, input.Lines[0].AmountToman) = (quantity, amount);
        (await Returns(s => s.CreateAsync(order, input, Ct))).IsSuccess.ShouldBeTrue();
    }
}
