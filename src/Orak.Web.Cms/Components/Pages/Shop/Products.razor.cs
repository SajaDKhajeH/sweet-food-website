using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class Products
{
    private IReadOnlyList<ShopCategoryItem>? _categories;
    private ShopProductPage? _products;
    private bool _isEditing;

    [SupplyParameterFromQuery(Name = "q")]
    public string? Search { get; set; }

    [SupplyParameterFromQuery(Name = "category")]
    public Guid? Category { get; set; }

    [SupplyParameterFromQuery(Name = "status")]
    public int? Status { get; set; }

    [SupplyParameterFromQuery(Name = "soldout")]
    public bool? SoldOut { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    protected override string Path => "/shop/products";

    private PublishStatus? ChosenStatus =>
        Status is { } status && Enum.IsDefined((PublishStatus)status) ? (PublishStatus)status : null;

    private bool IsSoldOut => SoldOut == true;

    private int ActiveFilters => (Category is null ? 0 : 1) + (ChosenStatus is null ? 0 : 1) + (IsSoldOut ? 1 : 0);

    private bool IsFiltered => !string.IsNullOrWhiteSpace(Search) || ActiveFilters > 0;

    protected override async Task<Result> LoadAsync()
    {
        if (_categories is null)
        {
            var categories = await CategoryService.ListAsync(CancellationToken.None);
            if (!categories.IsSuccess)
            {
                return categories;
            }

            _categories = categories.Value;
        }

        var filter = new ShopProductFilter(Search, Category, ChosenStatus, IsSoldOut);
        var products = await ProductService.ListAsync(filter, PageNumber ?? 1, CancellationToken.None);
        if (products.IsSuccess)
        {
            _products = products.Value;
        }

        return products;
    }

    private void ShowFilter(string? search, Guid? category, int? status, bool isSoldOut) => Show(new Dictionary<string, object?>
    {
        ["q"] = NullIfEmpty(search),
        ["category"] = category,
        ["status"] = status,
        ["soldout"] = isSoldOut ? true : null,
        ["page"] = null,
    });

    private async Task EditAsync(ShopProductItem product)
    {
        if (_isEditing)
        {
            return;
        }

        _isEditing = true;
        try
        {
            Result<ShopProductInput>? input = null;
            if (!await TryUseDatabaseAsync(async () => input = await ProductService.GetAsync(product.Id, CancellationToken.None)))
            {
                return;
            }

            if (!input!.IsSuccess)
            {
                Snackbar.Add(L[input.Error!.MessageKey], Severity.Error);
                return;
            }

            var dialog = await Dialogs.ShowAsync<QuickEditDialog>(
                FaDigits.ToPersian(product.Name),
                new DialogParameters<QuickEditDialog> { { d => d.Id, product.Id }, { d => d.Input, input.Value } },
                ActionDialog.Options);
            if (await dialog.Result is { Canceled: false })
            {
                Snackbar.Add(L["Cms.Form.Saved"], Severity.Success);
            }

            // Also after "cancel": it may be the answer to a message that the product has changed meanwhile.
            await ReloadAsync();
        }
        finally
        {
            _isEditing = false;
        }
    }

    private string CategoryName(Guid? id) =>
        FaDigits.ToPersian(_categories!.FirstOrDefault(c => c.Id == id)?.Name ?? L["Cms.List.All"]);
}
