using System.Globalization;
using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Reports;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Time;
using Orak.Web.Cms.Components.Pages.Shop;
using Orak.Web.Cms.Components.Pages.Shop.Reports;
using Orak.Web.Common;

namespace Orak.Web.Cms.Export;

/// <summary>The sheets of every file, read with the filter that is in the address of its page.</summary>
internal sealed class ExportSheets(
    ShopExportService exports,
    SalesReportService sales,
    PaymentsReportService payments,
    StockReportService stock,
    BestSellersReportService bestSellers,
    StockTurnReportService stockTurn,
    UnfinishedReportService unfinished,
    PlacesReportService places,
    ShippingSpeedReportService speed,
    DiscountsReportService discounts,
    BuyersReportService buyers,
    BuyerFileService buyerFiles,
    TimeProvider clock,
    CmsRoutes routes,
    IStringLocalizer<SharedResource> L)
{
    private const int MaxPages = 400;

    // Only clothes come in sizes.
    private string[] SizeColumn => routes.HasClothing ? [L["Public.Size.Title"]] : [];

    /// <returns>Null for a file that does not exist.</returns>
    public Func<IQueryCollection, CancellationToken, Task<Result<IReadOnlyList<Sheet>>>>? Find(string file) => file switch
    {
        ExportFile.Orders => OrdersAsync,
        ExportFile.Products => ProductsAsync,
        ExportFile.Sales => SalesAsync,
        ExportFile.Payments => PaymentsAsync,
        ExportFile.Stock => StockAsync,
        ExportFile.BestSellers => BestSellersAsync,
        ExportFile.StockTurn => StockTurnAsync,
        ExportFile.Unfinished => UnfinishedAsync,
        ExportFile.Places => PlacesAsync,
        ExportFile.Speed => SpeedAsync,
        ExportFile.Discounts => DiscountsAsync,
        ExportFile.Buyers => BuyersAsync,
        ExportFile.BuyerList => BuyerListAsync,
        _ => null,
    };

    private async Task<Result<IReadOnlyList<Sheet>>> OrdersAsync(IQueryCollection query, CancellationToken ct)
    {
        var filter = OrderFilterQuery.Read(query["q"], Number(query, "status"), Number(query, "period"), Number(query, "queue"));
        var orders = await exports.ListOrdersAsync(filter, ct);
        return Map(orders, found => new[]
        {
            new Sheet(
                L["Cms.Orders.Title"],
                [
                    L["Cms.Export.OrderCode"], L["Cms.Report.Date"], L["Cms.Export.PaidOn"], L["Cms.Orders.Status"], L["Cms.Report.Source"],
                    L["Cms.Orders.Buyer"], L["Cms.Order.Mobile"], L["Public.Checkout.Province"], L["Public.Checkout.City"], L["Cms.Settings.Address"],
                    L["Public.Checkout.PostalCode"], L["Cms.Export.Shipping"], L["Public.Order.TrackingCode"], L["Cms.Export.Goods"],
                    L["Cms.Export.Discount"], L["Cms.Export.DiscountName"], L["Cms.Export.ShippingPrice"], L["Cms.Export.Total"], L["Cms.Report.Returned"],
                    .. routes.HasClothing ? [L["Cms.Orders.RestDue"].Value, L["Cms.Export.Kept"].Value] : Array.Empty<string>(),
                ],
                Rows(found, x => [
                    x.Order.ReferenceCode, ExportText.Day(x.Order.PlacedAt), ExportText.Day(x.PaidAt), OrderStatusNames.For(L, x.Order.Status),
                    OrderTexts.For(L, x.Order.Source), x.Order.FullName, x.Mobile, x.Province, x.Order.City, x.Address, x.PostalCode,
                    x.Order.ShippingMethodName, x.TrackingCode, x.GoodsToman, x.DiscountToman, x.DiscountName,
                    x.ShippingToman, x.Order.TotalToman, x.ReturnedToman,
                    .. routes.HasClothing ? [x.Order.RestToman, x.KeptToman] : Array.Empty<object?>(),
                ])),
            new Sheet(
                L["Cms.Export.Lines"],
                [
                    L["Cms.Export.OrderCode"], L["Cms.Report.Date"], L["Cms.Orders.Status"], L["Cms.BestSellers.Product"], L["Cms.Export.Color"],
                    .. SizeColumn, L["Cms.Export.Unit"], L["Cms.Export.ListPrice"], L["Cms.Export.UnitPrice"], L["Cms.Export.Quantity"], L["Cms.Report.Amount"],
                    .. routes.HasClothing ? [L["Cms.Export.Measures"].Value] : Array.Empty<string>(),
                ],
                Rows(found.SelectMany(x => x.Lines.Select(line => (x.Order, Line: line))), x => [
                    x.Order.ReferenceCode, ExportText.Day(x.Order.PlacedAt), OrderStatusNames.For(L, x.Order.Status), x.Line.ProductName,
                    x.Line.ColorName, .. Size(x.Line.SizeName), SaleUnitNames.For(L, x.Line.SaleUnit), x.Line.ListPriceToman, x.Line.PriceToman, x.Line.Quantity,
                    x.Line.TotalToman, .. routes.HasClothing ? [GarmentNames.Of(L, x.Line.Measures)] : Array.Empty<object?>(),
                ])),
        });
    }

    private async Task<Result<IReadOnlyList<Sheet>>> ProductsAsync(IQueryCollection query, CancellationToken ct) =>
        Map(await exports.ListStockAsync(ct), found => new[]
        {
            new Sheet(
                L["Cms.Products.Title"],
                [
                    L["Cms.Product.Category"], L["Cms.BestSellers.Product"], L["Cms.Export.Color"], .. SizeColumn, L["Cms.Catalog.Status"], L["Cms.Export.IsOffered"],
                    L["Cms.Export.Unit"], L["Cms.Export.UnitPrice"], L["Cms.Report.Stock"], L["Cms.Report.Value"], L["Cms.ShopSettings.LowStock"],
                ],
                Rows(found, x => [
                    x.CategoryName, x.ProductName, x.ColorName, .. Size(x.SizeName), PublishStatusNames.For(L, x.Status),
                    x.IsActive ? L["Cms.Audit.Yes"] : L["Cms.Audit.No"], SaleUnitNames.For(L, x.Unit), x.PriceToman, x.Stock,
                    x.SizeName == SizeNames.MadeToMeasure ? null : x.PriceToman * x.Stock, x.LowStockQuantity,
                ])),
        });

    private async Task<Result<IReadOnlyList<Sheet>>> SalesAsync(IQueryCollection query, CancellationToken ct)
    {
        var report = await sales.GetAsync(Range(query), ct);
        if (!report.IsSuccess)
        {
            return Result.Failure<IReadOnlyList<Sheet>>(report.Error!);
        }

        return Map(await sales.ListLinesAsync(report.Value.Range, ct), lines => new[]
        {
            new Sheet(
                L["Cms.Reports.Sales"],
                [
                    L["Cms.Report.From"], L["Cms.Report.To"], L["Cms.Report.Orders"], L["Cms.Report.Sales"], L["Cms.Report.Returned"], L["Cms.Report.Net"],
                ],
                Rows(report.Value.Buckets, x => [ExportText.Day(x.From), ExportText.Day(x.To), x.Orders, x.SalesToman, x.ReturnedToman, x.NetToman])),
            new Sheet(
                L["Cms.Export.Lines"],
                [
                    L["Cms.Report.Date"], L["Cms.Export.OrderCode"], L["Cms.Export.Kind"], L["Cms.Report.Source"], L["Cms.BestSellers.Product"],
                    L["Cms.Export.Color"], .. SizeColumn, L["Cms.Export.Unit"], L["Cms.Export.Quantity"], L["Cms.Report.Amount"],
                ],
                Rows(lines, x => [
                    ExportText.Day(x.At), x.ReferenceCode, x.IsReturn ? L["Cms.Report.Returned"] : L["Cms.Report.Sales"], OrderTexts.For(L, x.Source),
                    x.ProductName, x.ColorName, .. Size(x.SizeName), SaleUnitNames.For(L, x.Unit), x.Quantity, x.AmountToman,
                ])),
        });
    }

    private async Task<Result<IReadOnlyList<Sheet>>> PaymentsAsync(IQueryCollection query, CancellationToken ct) =>
        Map(await payments.GetAsync(Range(query), ct), report =>
        [
            new Sheet(
                L["Cms.Reports.Payments"],
                [
                    L["Cms.Report.Date"], L["Cms.Export.Hour"], L["Cms.Export.OrderCode"], L["Cms.Orders.Buyer"], L["Cms.Order.PaymentMethod"],
                    L["Cms.Report.Reference"], L["Cms.Report.Received"], L["Cms.Report.Refunded"],
                ],
                Rows(report.Items, x => [
                    ExportText.Day(x.At), ExportText.Time(x.At), x.ReferenceCode, x.FullName,
                    x.Gateway.Length == 0 ? null : OrderTexts.PaidBy(L, x.Gateway), x.Reference,
                    x.IsRefund ? null : x.AmountToman, x.IsRefund ? x.AmountToman : null,
                ])),
            new Sheet(
                L["Cms.Orders.RefundDue"],
                [L["Cms.Report.Date"], L["Cms.Export.OrderCode"], L["Cms.Orders.Buyer"], L["Cms.Report.Amount"]],
                Rows(report.Due, x => [ExportText.Day(x.Since), x.ReferenceCode, x.FullName, x.AmountToman])),
            .. routes.HasClothing
                ? [
                    new Sheet(
                        L["Cms.Orders.RestDue"],
                        [L["Cms.Report.Date"], L["Cms.Export.OrderCode"], L["Cms.Orders.Buyer"], L["Cms.Orders.Status"], L["Cms.Report.Amount"]],
                        Rows(report.Rests, x => [ExportText.Day(x.Since), x.ReferenceCode, x.FullName, OrderStatusNames.For(L, x.Status), x.AmountToman])),
                ]
                : Array.Empty<Sheet>(),
        ]);

    private async Task<Result<IReadOnlyList<Sheet>>> StockAsync(IQueryCollection query, CancellationToken ct)
    {
        var filter = new StockReportFilter(
            Guid.TryParse(query["category"], out var category) ? category : null, Choice<StockState>(query, "state"));
        return Map(
            await AllPagesAsync<StockReport, StockReportItem>(page => stock.GetAsync(filter, page, ct), r => (r.Items, r.TotalCount)),
            items => new[]
            {
                new Sheet(
                    L["Cms.Reports.Stock"],
                    [
                        L["Cms.BestSellers.Product"], L["Cms.Export.Color"], .. SizeColumn, L["Cms.Product.Category"], L["Cms.Export.Unit"], L["Cms.Report.Stock"],
                        L["Cms.Report.StockState"], L["Cms.Report.Value"],
                    ],
                    Rows(items, x => [
                        x.ProductName, x.ColorName, .. Size(x.SizeName), x.CategoryName, SaleUnitNames.For(L, x.Unit), x.Stock, ReportTexts.For(L, x.State), x.ValueToman,
                    ])),
            });
    }

    private async Task<Result<IReadOnlyList<Sheet>>> BestSellersAsync(IQueryCollection query, CancellationToken ct) =>
        Map(
            await bestSellers.GetAsync(
                Range(query), GroupOf(query), query["sort"] == "quantity", ct),
            items => new[]
            {
                new Sheet(
                    L["Cms.Reports.BestSellers"],
                    [
                        L["Cms.Export.Name"], L["Cms.Export.Color"], .. SizeColumn, .. routes.HasFabric ? [L["Cms.Report.Metres"].Value] : Array.Empty<string>(),
                        L["Cms.Report.Pieces"], L["Cms.Report.Amount"], L["Cms.Export.SharePercent"],
                    ],
                    Rows(items, x => [
                        x.Name, x.ColorName, .. Size(x.SizeName), .. routes.HasFabric ? [x.Metres] : Array.Empty<object?>(), x.Pieces, x.AmountToman, Math.Round(x.Share, 2),
                    ])),
            });

    private async Task<Result<IReadOnlyList<Sheet>>> StockTurnAsync(IQueryCollection query, CancellationToken ct) =>
        Map(await stockTurn.GetAsync(Number(query, "days") ?? 0, ct), report => new[]
        {
            new Sheet(L["Cms.StockTurn.Selling"], TurnColumns(), Rows(report.Selling, TurnRow)),
            new Sheet(L["Cms.StockTurn.Unsold"], TurnColumns(), Rows(report.Unsold, TurnRow)),
        });

    private async Task<Result<IReadOnlyList<Sheet>>> UnfinishedAsync(IQueryCollection query, CancellationToken ct) =>
        Map(await unfinished.GetAsync(Range(query), ct), report => new[]
        {
            new Sheet(
                L["Cms.Reports.Unfinished"],
                [L["Cms.Unfinished.Outcome"], L["Cms.Report.Orders"], L["Cms.Report.Amount"]],
                Rows(report.Outcomes, x => [ReportTexts.For(L, x.Outcome), x.Orders, x.AmountToman])),
            new Sheet(
                L["Cms.Unfinished.Reasons"],
                [L["Cms.Unfinished.Reason"], L["Cms.Report.Orders"], L["Cms.Report.Amount"]],
                Rows(report.Reasons, x => [ReportTexts.For(L, x.Reason), x.Orders, x.AmountToman])),
        });

    private async Task<Result<IReadOnlyList<Sheet>>> PlacesAsync(IQueryCollection query, CancellationToken ct) =>
        Map(await places.GetAsync(Range(query), ct), report => new[]
        {
            PlaceSheet(L["Cms.Places.Provinces"], report.Provinces),
            PlaceSheet(L["Cms.Places.Cities"], report.Cities),
            PlaceSheet(L["Cms.Places.Methods"], report.Methods),
        });

    private async Task<Result<IReadOnlyList<Sheet>>> DiscountsAsync(IQueryCollection query, CancellationToken ct) =>
        Map(await discounts.GetAsync(Range(query), ct), report => new[]
        {
            new Sheet(
                L["Cms.Reports.Discounts"],
                [
                    L["Cms.Export.Name"], L["Cms.Export.Kind"], L["Cms.Export.Code"], L["Cms.Report.Orders"], L["Cms.DiscountsReport.Sales"],
                    L["Cms.DiscountsReport.GivenColumn"],
                ],
                Rows(report.Items, x => [x.Name, DiscountNames.For(L, x.Kind), x.Code, x.Orders, x.SalesToman, x.GivenToman])),
        });

    private async Task<Result<IReadOnlyList<Sheet>>> SpeedAsync(IQueryCollection query, CancellationToken ct) =>
        Map(await speed.GetAsync(Range(query), ct), report => new[]
        {
            new Sheet(
                L["Cms.Speed.Waiting"],
                [L["Cms.Export.OrderCode"], L["Cms.Orders.Buyer"], L["Cms.Orders.Status"], L["Cms.Export.PaidOn"]],
                Rows(report.Waiting, x => [x.ReferenceCode, x.FullName, OrderStatusNames.For(L, x.Status), ExportText.Day(x.PaidAt)])),
            new Sheet(
                L["Cms.Reports.Speed"],
                [L["Cms.Speed.Time"], L["Cms.Report.Orders"]],
                Rows(report.ByDays.Index(), x => [ReportTexts.ShippedWithin(L, x.Index), x.Item])),
        });

    private async Task<Result<IReadOnlyList<Sheet>>> BuyersAsync(IQueryCollection query, CancellationToken ct) =>
        Map(await buyers.GetAsync(Range(query), ct), report => new[]
        {
            new Sheet(
                L["Cms.Reports.Buyers"],
                [L["Cms.Buyers.Kind"], L["Cms.Buyers.Count"], L["Cms.Report.Amount"]],
                [[L["Cms.Buyers.New"], report.New, report.NewToman], [L["Cms.Buyers.Returning"], report.Returning, report.ReturningToman]]),
            BuyerSheet(L["Cms.Buyers.Top"], report.Top),
        });

    private async Task<Result<IReadOnlyList<Sheet>>> BuyerListAsync(IQueryCollection query, CancellationToken ct)
    {
        var filter = new BuyerFilter(query["q"], Choice<BuyerSort>(query, "sort") ?? BuyerSort.Latest, bool.TryParse(query["quiet"], out var quiet) && quiet);
        return Map(
            await AllPagesAsync<BuyerPage, BuyerItem>(page => buyerFiles.ListAsync(filter, page, ct), r => (r.Items, r.TotalCount)),
            items => new[] { BuyerSheet(L["Cms.Buyers.Title"], items) });
    }

    private Sheet BuyerSheet(string name, IReadOnlyList<BuyerItem> items) => new(
        name,
        [
            L["Cms.Orders.Buyer"], L["Cms.Order.Mobile"], L["Public.Checkout.City"], L["Cms.Report.Orders"], L["Cms.Report.Amount"],
            L["Cms.Buyers.LastPurchase"],
        ],
        Rows(items, x => [x.Name, x.Mobile, x.City, x.Orders, x.GoodsToman, ExportText.Day(x.LastPaidAt)]));

    private Sheet PlaceSheet(string name, IReadOnlyList<PlacesReportItem> items) => new(
        name,
        [L["Cms.Export.Name"], L["Public.Checkout.Province"], L["Cms.Report.Orders"], L["Cms.Report.Amount"], L["Cms.Report.Shipping"]],
        Rows(items, x => [ReportTexts.Place(L, x.Name), x.Region, x.Orders, x.GoodsToman, x.ShippingToman]));

    private string[] TurnColumns() =>
    [
        L["Cms.BestSellers.Product"], L["Cms.Export.Color"], .. SizeColumn, L["Cms.Export.Unit"], L["Cms.Report.Stock"], L["Cms.StockTurn.Sold"],
        L["Cms.StockTurn.DaysLeft"], L["Cms.Report.Value"],
    ];

    private object?[] TurnRow(StockTurnItem x) =>
        [x.ProductName, x.ColorName, .. Size(x.SizeName), SaleUnitNames.For(L, x.Unit), x.Stock, x.Sold, x.DaysLeft, x.ValueToman];

    private object?[] Size(string? size) => routes.HasClothing ? [size is null ? null : GoodsNames.Size(L, size)] : [];

    private BestSellerGroup GroupOf(IQueryCollection query) =>
        Choice<BestSellerGroup>(query, "group") is { } group && (group != BestSellerGroup.Size || routes.HasClothing) ? group : BestSellerGroup.Product;

    private ReportRange Range(IQueryCollection query) => ReportRange.Of(
        (ReportPeriod)(Number(query, "period") ?? 0), TehranTime.DayOf(clock.GetUtcNow()), DayOf(query, "from"), DayOf(query, "to"));

    private static DateOnly? DayOf(IQueryCollection query, string name) =>
        DateOnly.TryParse(query[name], CultureInfo.InvariantCulture, out var day) ? day : null;

    private static int? Number(IQueryCollection query, string name) =>
        int.TryParse(query[name], NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static T? Choice<T>(IQueryCollection query, string name)
        where T : struct, Enum =>
        Number(query, name) is { } number && Enum.IsDefined((T)Enum.ToObject(typeof(T), number)) ? (T)Enum.ToObject(typeof(T), number) : null;

    private static List<IReadOnlyList<object?>> Rows<T>(IEnumerable<T> items, Func<T, object?[]> cellsOf) => [.. items.Select(cellsOf)];

    private static Result<IReadOnlyList<Sheet>> Map<T>(Result<T> read, Func<T, IReadOnlyList<Sheet>> make) =>
        read.IsSuccess ? Result.Success(make(read.Value)) : Result.Failure<IReadOnlyList<Sheet>>(read.Error!);

    /// <summary>Of a list that is made for a page.</summary>
    private static async Task<Result<IReadOnlyList<TItem>>> AllPagesAsync<TPage, TItem>(
        Func<int, Task<Result<TPage>>> read, Func<TPage, (IReadOnlyList<TItem> Items, int TotalCount)> split)
    {
        List<TItem> all = [];
        for (var page = 1; page <= MaxPages; page++)
        {
            var result = await read(page);
            if (!result.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<TItem>>(result.Error!);
            }

            var (items, total) = split(result.Value);
            all.AddRange(items);
            if (items.Count == 0 || all.Count >= total)
            {
                break;
            }
        }

        return Result.Success<IReadOnlyList<TItem>>(all);
    }
}
