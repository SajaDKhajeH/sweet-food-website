using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Reports;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Time;

namespace Orak.IntegrationTests;

/// <summary>The numbers of the reports (SHOP.md §11).</summary>
public sealed partial class ShopSiteTests
{
    private DateOnly Today => TehranTime.DayOf(site.Clock.GetUtcNow());

    [Fact]
    [Trait("Feature", "F-SHP-29")]
    public async Task SalesReport_CountsSalesOnThePaidDayAndReturnsOnTheirOwn()
    {
        NextNoon();
        var (kept, _, variant) = await PlacePaidOrder();
        var cancelled = await PlaceByPhone(variant, days: 3);
        (await Manual(s => s.RecordPaymentAsync(cancelled, ManualPaymentMethod.Cash, null, Ct))).IsSuccess.ShouldBeTrue();
        await PlaceByPhone(variant, days: 3);
        var paidDay = Today;

        NextNoon();
        await SellInStore(variant, "1.5");
        await Send(kept.Id, "0.5", "90000", other: "45000");
        await Send(cancelled, "0.5", "92500", other: null);
        (await Handle(s => s.CancelAsync(cancelled, OrderCancelReason.BuyerRequest, Ct))).IsSuccess.ShouldBeTrue();

        // An order that nobody paid is no sale and no return.
        var unpaid = (await Orders()).Single(o => o.Status == OrderStatus.PendingPayment);
        (await Handle(s => s.CancelAsync(unpaid.Id, OrderCancelReason.Payment, Ct))).IsSuccess.ShouldBeTrue();

        var report = (await Sales(ReportRange.Of(ReportPeriod.Custom, Today, paidDay, Today))).Value;
        report.Figures.ShouldBe(new SalesFigures(3, 185_000 + 370_000 + 277_500, 135_000 + 370_000, 45_000, 4.5m - 0.5m - 2, 0));
        report.Buckets.ShouldBe(
        [
            new(paidDay, paidDay, 2, 555_000, 0),
            new(Today, Today, 1, 277_500, 505_000),
        ]);
        report.Sources.ShouldBe([new(OrderSource.Site, 1, 185_000), new(OrderSource.Phone, 1, 370_000), new(OrderSource.InStore, 1, 277_500)]);
        report.Figures.AverageToman.ShouldBe(277_500);
        report.Figures.NetToman.ShouldBe(327_500);

        // Together with the shipping it is the money that the shop keeps.
        var payments = (await Payments(report.Range)).Value;
        (payments.ReceivedToman - payments.DueToman).ShouldBe(report.Figures.NetToman + report.Figures.ShippingToman);

        var today = (await Sales(ReportRange.Of(ReportPeriod.Today, Today))).Value;
        today.Figures.NetToman.ShouldBe(-227_500);
        today.Before.SalesToman.ShouldBe(555_000);
        (await Use<SalesReportService, Result<(decimal Today, decimal Month)>>(s => s.GetTotalsAsync(Ct))).Value.Today.ShouldBe(-227_500);

        var year = (await Sales(ReportRange.Of(ReportPeriod.Custom, Today, Today.AddDays(-300), Today))).Value;
        year.Buckets.Count.ShouldBeInRange(10, 11);
        year.Buckets[0].To.ShouldBe(JalaliDate.AddMonths(JalaliDate.StartOfMonth(year.Range.From), 1).AddDays(-1));
        year.Buckets.Sum(b => b.NetToman).ShouldBe(327_500);

        async Task Send(Guid order, string quantity, string amount, string? other)
        {
            var input = (await Returns(s => s.StartAsync(order, Ct))).Value.Input;
            (input.Reason, input.OtherToman) = (OrderReturnReason.Defective, other);
            (input.Lines[0].Quantity, input.Lines[0].AmountToman) = (quantity, amount);
            (await Returns(s => s.CreateAsync(order, input, Ct))).IsSuccess.ShouldBeTrue();
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-29")]
    public async Task PaymentsReport_HasEveryPaymentTheRefundsAndWhatIsOwed()
    {
        NextNoon();
        var (order, _, variant) = await PlacePaidOrder();
        await SellInStore(variant, "1");
        (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.OutOfStock, Ct))).IsSuccess.ShouldBeTrue();
        var range = ReportRange.Of(ReportPeriod.Today, Today);

        var before = (await Payments(range)).Value;
        (before.ReceivedToman, before.RefundedToman, before.DueToman).ShouldBe((230_000 + 185_000, 0, 230_000));
        before.Methods.ShouldBe([new(null, OnlinePaymentMethod.Card, 1, 230_000), new(ManualPaymentMethod.Cash, null, 1, 185_000)]);
        before.Due.ShouldHaveSingleItem().ReferenceCode.ShouldBe(order.ReferenceCode);

        var payment = (await Handle(s => s.GetAsync(order.Id, Ct))).Value.Payments.Single();
        NextNoon();
        (await Handle(s => s.RecordRefundAsync(payment.Id, "991", null, Ct))).IsSuccess.ShouldBeTrue();

        (await Payments(range)).Value.RefundedToman.ShouldBe(0, "it went back a day later");
        var after = (await Payments(ReportRange.Of(ReportPeriod.Today, Today))).Value;
        var refund = after.Items.ShouldHaveSingleItem();
        (refund.IsRefund, refund.AmountToman, refund.Reference, after.DueToman).ShouldBe((true, 230_000, "991", 0));
        after.Days.ShouldBe([new(Today, 0, 0, 230_000)]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-29")]
    public async Task StockReport_HasTheLeastFirstAndItsValueForTheOwnerOnly()
    {
        var category = await AddCategory("Fabric");
        await AddProduct(category, "Plenty", p => p.Variants = [new() { ColorName = "Red", Stock = "10" }, new() { ColorName = "Blue", Stock = "0" }]);
        await AddProduct(await AddCategory("Other"), "Buttons", p => (p.SaleUnit, p.MinQuantity, p.QuantityStep, p.Variants) =
            (SaleUnit.Piece, "1", "1", [new() { Stock = "3" }]));
        await AddProduct(category, "Draft", p => p.Status = Orak.SharedKernel.Publishing.PublishStatus.Draft);

        var all = (await StockLeft(new())).Value;
        all.Items.Select(i => (i.ProductName, i.ColorName, i.Stock, i.State)).ShouldBe(
        [
            ("Plenty", "Blue", 0, StockState.SoldOut),
            ("Buttons", null, 3, StockState.Available),
            ("Plenty", "Red", 10, StockState.Available),
        ]);
        (all.TotalCount, all.SoldOut, all.Metres, all.Pieces).ShouldBe((3, 1, 10, 3));
        all.ValueToman.ShouldBe(all.Items.Sum(i => i.ValueToman));
        all.ValueToman!.Value.ShouldBeGreaterThan(0);

        (await LowOnStock()).Value.ShouldBe(0, "no limit is set");
        await Change(async db =>
        {
            var settings = new ShopSettings();
            db.Add(settings);
            db.Entry(settings).Property(s => s.LowStockQuantity).CurrentValue = 5;
            await db.SaveChangesAsync(Ct);
        });
        (await LowOnStock()).Value.ShouldBe((await StockLeft(new())).Value.Low);
        (await StockLeft(new(State: StockState.Low))).Value.Items.ShouldHaveSingleItem().ProductName.ShouldBe("Buttons");

        (await StockLeft(new(category, StockState.SoldOut))).Value.Items.ShouldHaveSingleItem().ColorName.ShouldBe("Blue");
        (await Use<StockReportService, Result<StockReport>>(s => s.GetAsync(new(), int.MaxValue, Ct))).Value.Items.ShouldBeEmpty();
        await AsEditor(async () =>
        {
            var seen = (await StockLeft(new())).Value;
            (seen.TotalCount, seen.ValueToman).ShouldBe((3, null));
            seen.Items.ShouldAllBe(i => i.ValueToman == null);
        });
    }

    [Fact]
    [Trait("Feature", "F-SHP-29")]
    public async Task Reports_AreClosedForAnEditorAndEmptyForAnotherTenant()
    {
        NextNoon();
        await PlacePaidOrder();
        var today = ReportRange.Of(ReportPeriod.Today, Today);
        await AsEditor(async () =>
        {
            (await Sales(today)).Error!.Code.ShouldBe("identity.access.denied");
            (await Payments(today)).Error!.Code.ShouldBe("identity.access.denied");
            (await LowOnStock()).IsSuccess.ShouldBe((await StockLeft(new())).IsSuccess);
            (await Use<SalesReportService, Result<(decimal, decimal)>>(s => s.GetTotalsAsync(Ct))).IsSuccess.ShouldBeFalse();
        });

        (_, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Sales(today)).Value.IsEmpty.ShouldBeTrue();
        (await Payments(today)).Value.Items.ShouldBeEmpty();
        (await StockLeft(new())).Value.TotalCount.ShouldBe(0);
        (await LowOnStock()).Value.ShouldBe(0);
    }

    /// <summary>Far from midnight, so that a test stays on one day.</summary>
    private void NextNoon() =>
        site.Clock.Advance(TehranTime.StartOf(Today.AddDays(1)).AddHours(12) - site.Clock.GetUtcNow());

    private async Task SellInStore(Guid variant, string quantity) => (await Manual(s => s.PlaceAsync(
        Guid.CreateVersion7(),
        new()
        {
            Source = OrderSource.InStore,
            PaymentMethod = ManualPaymentMethod.Cash,
            Lines = [new() { VariantId = variant, Quantity = quantity }],
        },
        Ct))).IsSuccess.ShouldBeTrue();

    private Task<Result<SalesReport>> Sales(ReportRange range) =>
        Use<SalesReportService, Result<SalesReport>>(s => s.GetAsync(range, Ct));

    private Task<Result<PaymentsReport>> Payments(ReportRange range) =>
        Use<PaymentsReportService, Result<PaymentsReport>>(s => s.GetAsync(range, Ct));

    private Task<Result<StockReport>> StockLeft(StockReportFilter filter) =>
        Use<StockReportService, Result<StockReport>>(s => s.GetAsync(filter, 1, Ct));

    private Task<Result<int>> LowOnStock() => Use<StockReportService, Result<int>>(s => s.CountLowAsync(Ct));
}
