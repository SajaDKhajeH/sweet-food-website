using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>Writes down an order of somebody on the phone or in the shop.</summary>
public sealed partial class ManualOrder : IDisposable
{
    private static readonly int[] ReserveChoices = [1, 3, ManualOrderService.MaxReservedDays];

    // The form is sent with it, so that a second press never makes a second order.
    private readonly Guid _formId = Guid.CreateVersion7();
    private readonly ManualOrderInput _input = new();
    private readonly List<(ManualOrderProduct Product, ManualOrderLineInput Line)> _lines = [];

    // The search and the form share one database context.
    private readonly SemaphoreSlim _database = new(1, 1);
    private IReadOnlyList<CheckoutShipping>? _shipping;
    private IReadOnlyList<ManualOrderProduct>? _found;
    private string? _search;
    private int? _depositPercent;

    private bool IsInStore => _input.Source == OrderSource.InStore;

    private decimal Goods => _lines.Sum(l => TotalOf(l.Product, l.Line));

    private decimal Total => Goods
        + (IsInStore ? 0 : _shipping!.FirstOrDefault(m => m.Id == _input.ShippingMethodId)?.PriceFor(Goods) ?? 0);

    /// <summary>What is paid later when the buyer pays a deposit; zero when nothing is sewn or the shop takes none.</summary>
    private decimal Rest => IsInStore
        ? 0
        : ManualOrderService.RestOf(_lines.Select(l => (l.Product.SizeName, TotalOf(l.Product, l.Line))), _depositPercent);

    public void Dispose() => _database.Dispose();

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var shipping = await ManualOrders.ListShippingAsync(CancellationToken.None);
        if (!shipping.IsSuccess)
        {
            LoadError = L[shipping.Error!.MessageKey];
            return;
        }

        var found = await ManualOrders.SearchAsync(null, CancellationToken.None);
        _found = found.IsSuccess ? found.Value : null;
        _depositPercent = await ManualOrders.FindDepositAsync(CancellationToken.None) is { IsSuccess: true } deposit ? deposit.Value : null;
        _shipping = shipping.Value;
    }

    private async Task SearchAsync(string? text)
    {
        _search = text;
        using var progress = Progress.Start();
        await _database.WaitAsync();
        try
        {
            // Somebody who types on asks again.
            if (_search == text && await ManualOrders.SearchAsync(text, CancellationToken.None) is { IsSuccess: true } found)
            {
                _found = found.Value;
            }
        }
        finally
        {
            _database.Release();
        }
    }

    private void Add(ManualOrderProduct product)
    {
        // The same colour can be cut twice, so it may be there already.
        _lines.Add((product, new ManualOrderLineInput
        {
            VariantId = product.VariantId,
        }));
        KeepLines();
    }

    private void Remove(int index)
    {
        _lines.RemoveAt(index);
        KeepLines();

        // The errors name a line by its place.
        Errors.ClearAll(nameof(ManualOrderInput.Lines));
    }

    private void KeepLines() => _input.Lines = [.. _lines.Select(l => l.Line)];

    // Finished even if the page is closed meanwhile: the user has pressed the button.
    private async Task SaveAsync()
    {
        var id = Guid.Empty;
        if (await RunAsync(async () =>
            {
                await _database.WaitAsync();
                try
                {
                    var placed = await ManualOrders.PlaceAsync(_formId, _input, CancellationToken.None);
                    id = placed.IsSuccess ? placed.Value : id;
                    return (Result)placed;
                }
                finally
                {
                    _database.Release();
                }
            }))
        {
            Snackbar.Add(L["Cms.ManualOrder.Saved"], MudBlazor.Severity.Success);
            Form?.Release();
            Navigation.NavigateTo($"/shop/orders/{id}");
        }
    }

    private static decimal TotalOf(ManualOrderProduct product, ManualOrderLineInput line) =>
        SaleQuantity.TryParse(line.Quantity, out var quantity)
            ? SaleQuantity.TotalToman(PersianNumber.TryParse(line.PriceToman, out var price) ? price : SitePrice(product, line), quantity)
            : 0;

    /// <summary>With the discounts of the site at the typed quantity.</summary>
    private static decimal SitePrice(ManualOrderProduct product, ManualOrderLineInput line) =>
        product.Price.At(SaleQuantity.TryParse(line.Quantity, out var quantity) ? quantity : 0).Toman;

    private string NameOf(ManualOrderProduct product) => GoodsNames.Full(L, product.ProductName, product.ColorName, product.SizeName);

    private string StockOf(ManualOrderProduct product)
    {
        var unit = SaleUnitNames.For(L, product.SaleUnit);
        return L["Cms.ManualOrder.PriceAndStock", PersianNumber.Format(product.Price.Toman), unit, PersianNumber.Format(product.Stock)];
    }

    private string? ShippingName(Guid? id) => _shipping!.FirstOrDefault(m => m.Id == id) is { } method
        ? $"{FaDigits.ToPersian(method.Name)} ({ShippingPriceNames.For(L, method.PriceFor(Goods), method.IsPaidToCarrier)})"
        : null;
}
