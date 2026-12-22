using Microsoft.AspNetCore.Components;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>The filter lives in the address, so that "back" from a product returns to the same list.</summary>
public sealed partial class Products
{
    private IReadOnlyList<ShopCategoryItem>? _categories;
    private ShopProductPage? _products;
    private string? _error;
    private bool _loading;
    private bool _stale;

    [SupplyParameterFromQuery(Name = "q")]
    public string? Search { get; set; }

    [SupplyParameterFromQuery(Name = "category")]
    public Guid? Category { get; set; }

    [SupplyParameterFromQuery(Name = "status")]
    public int? Status { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    private PublishStatus? ChosenStatus =>
        Status is { } status && Enum.IsDefined((PublishStatus)status) ? (PublishStatus)status : null;

    private bool IsFiltered => !string.IsNullOrWhiteSpace(Search) || Category is not null || ChosenStatus is not null;

    private int PageCount =>
        (_products!.TotalCount + ShopProductService.PageSize - 1) / ShopProductService.PageSize;

    protected override async Task OnParametersSetAsync()
    {
        // The address can change while the last list is still being read, and the database context does one thing at
        // a time. The call that is under way then reads once more.
        _stale = true;
        if (_loading)
        {
            return;
        }

        _loading = true;
        try
        {
            while (_stale)
            {
                _stale = false;
                await LoadAsync();
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task LoadAsync()
    {
        if (_categories is null)
        {
            var categories = await CategoryService.ListAsync(CancellationToken.None);
            if (!categories.IsSuccess)
            {
                _error = L[categories.Error!.MessageKey];
                return;
            }

            _categories = categories.Value;
        }

        var filter = new ShopProductFilter(Search, Category, ChosenStatus);
        var products = await ProductService.ListAsync(filter, PageNumber ?? 1, CancellationToken.None);
        if (products.IsSuccess)
        {
            _products = products.Value;
        }
        else
        {
            _error = L[products.Error!.MessageKey];
        }
    }

    private void Show(string? search, Guid? category, int? status, int page) =>
        Navigation.NavigateTo(
            Navigation.GetUriWithQueryParameters(new Dictionary<string, object?>
            {
                ["q"] = string.IsNullOrWhiteSpace(search) ? null : search,
                ["category"] = category,
                ["status"] = status,
                ["page"] = page > 1 ? page : null,
            }),
            replace: true);

    private string CategoryName(Guid? id) =>
        _categories!.FirstOrDefault(c => c.Id == id)?.Name ?? L["Cms.List.All"];

    private string StatusName(PublishStatus? status) =>
        status is { } value ? PublishStatusNames.For(L, value) : L["Cms.List.All"];
}
