using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class ProductEdit
{
    internal const int NumberMaxLength = 20;

    private const string VariantsPrefix = nameof(ShopProductInput.Variants) + "-";

    private IReadOnlyList<ShopCategoryItem> _categories = [];
    private IReadOnlyList<SizeChartItem> _charts = [];
    private IReadOnlyList<DiscountChoice> _matches = [];

    // Null in a shop that sells no clothing.
    private GarmentStock? _stock;
    private RichTextEditor? _description;
    private int? _dragged;
    private int? _over;

    // Null while visitors do not see it.
    private string? _visiblePath;

    /// <summary>A product that the new one is like.</summary>
    [SupplyParameterFromQuery(Name = "from")]
    public Guid? From { get; set; }

    protected override string List => "/shop/products";

    protected override PublishStatus Status
    {
        get => Input!.Status;
        set => Input!.Status = value;
    }

    private string Unit => SaleUnitNames.For(L, Input!.SaleUnit);

    private SizeChartItem? Chart => _charts.FirstOrDefault(c => c.Id == Input!.SizeChartId);

    private string ColorsTitle => _stock is null ? L["Cms.Product.Colors"] : L["Cms.Garment.ColorsAndSizes"];

    private IReadOnlyList<(string Id, string Text)> Sections =>
    [
        ("main", L["Cms.Product.Main"]),
        ("sale", L["Cms.Product.Sale"]),
        ("colors", ColorsTitle),
        ("images", L["Cms.Product.Images"]),
        .. Existing.HasClothing ? [("garment", L["Cms.Garment.Title"])] : Array.Empty<(string, string)>(),
        ("details", L["Cms.Product.Details"]),
        .. _matches.Count > 0 ? [("matches", L["Cms.Garment.Matches"])] : Array.Empty<(string, string)>(),
        ("seo", L["Cms.Catalog.Seo"]),
    ];

    protected override string? NameOf(ShopProductInput input) => input.Name;

    protected override string PathOf(ShopProductInput input) => ShopPath.Product + SiteAddress.SlugOf(input.Slug, input.Name);

    protected override (string Title, string Question) AskToDelete(string name) =>
        (L["Cms.Product.DeleteTitle"], L["Cms.Product.DeleteQuestion", name]);

    protected override async Task<Result> PrepareAsync()
    {
        var categories = await CategoryService.ListAsync(CancellationToken.None);
        _categories = categories.IsSuccess ? categories.Value : [];
        if (!categories.IsSuccess || !Existing.HasClothing)
        {
            return categories;
        }

        var charts = await ChartService.ListAsync(CancellationToken.None);
        _charts = charts.IsSuccess ? charts.Value : [];
        if (!charts.IsSuccess)
        {
            return charts;
        }

        var matches = await ProductService.ListMatchChoicesAsync(Id, CancellationToken.None);
        _matches = matches.IsSuccess ? matches.Value : [];
        return matches;
    }

    protected override async Task<Result<ShopProductInput>> StartAsync() => Laid(await NewAsync());

    private async Task<Result<ShopProductInput>> NewAsync()
    {
        if (From is not { } from)
        {
            return Result.Success(ProductService.Start());
        }

        var copy = await ProductService.GetCopyAsync(from, CancellationToken.None);
        if (copy.IsSuccess)
        {
            copy.Value.Name = L["Cms.Product.CopyName", copy.Value.Name!];
        }

        return copy;
    }

    protected override async Task<Result<ShopProductInput>> ReadAsync(Guid id)
    {
        var product = await ProductService.GetAsync(id, CancellationToken.None);
        _visiblePath = product.IsSuccess && product.Value.Status == PublishStatus.Published && HasVisibleCategory(product.Value)
            ? PathOf(product.Value)
            : null;
        return Laid(product);
    }

    // The colours and sizes of a garment are filled in as a table.
    private Result<ShopProductInput> Laid(Result<ShopProductInput> product)
    {
        _stock = product.IsSuccess && Existing.HasClothing ? GarmentStock.From(product.Value) : null;
        if (_stock is not null && product.Value.ModelSize is { } worn)
        {
            product.Value.ModelSize = GoodsNames.Size(L, worn);
        }

        return product;
    }

    protected override async Task<Result> StoreAsync(ShopProductInput input)
    {
        input.DescriptionHtml = await _description!.ReadAsync();
        _stock?.WriteTo(input);
        return await ProductService.SaveAsync(Id, input, CancellationToken.None);
    }

    protected override Task<Result> RemoveAsync(Guid id) => ProductService.DeleteAsync(id, CancellationToken.None);

    protected override void TellSaved(ShopProductInput input)
    {
        if (input.Status == PublishStatus.Published && !HasVisibleCategory(input))
        {
            Snackbar.Add(L["Cms.Product.SavedInHiddenCategory", CategoryOf(input.CategoryId)!.Name].Value, Severity.Warning);
        }
        else
        {
            base.TellSaved(input);
        }
    }

    // The section that has the field.
    private static string SectionOf(string? field) => field switch
    {
        nameof(ShopProductInput.Name) or nameof(ShopProductInput.CategoryId) or nameof(ShopProductInput.ShortDescription)
            or nameof(ShopProductInput.Status) => "main",
        nameof(ShopProductInput.SaleUnit) or nameof(ShopProductInput.PriceToman) or nameof(ShopProductInput.MinQuantity)
            or nameof(ShopProductInput.QuantityStep) or nameof(ShopProductInput.LowStockQuantity) => "sale",
        nameof(ShopProductInput.Variants) or nameof(ShopProductInput.AskedMeasures) or nameof(ShopProductInput.PreparationDays)
            or nameof(ShopProductInput.SewingExtraToman) => "colors",
        nameof(ShopProductInput.SizeChartId) or nameof(ShopProductInput.Fit) or nameof(ShopProductInput.Stretch)
            or nameof(ShopProductInput.Sheerness) or nameof(ShopProductInput.ModelHeightCm) or nameof(ShopProductInput.ModelSize) => "garment",
        nameof(ShopProductInput.MatchIds) => "matches",
        nameof(ShopProductInput.ImageIds) => "images",
        nameof(ShopProductInput.Slug) or nameof(ShopProductInput.SeoTitle) or nameof(ShopProductInput.SeoDescription) => "seo",
        not null when field.StartsWith(VariantsPrefix, StringComparison.Ordinal) => "colors",
        not null => "details",
        null => string.Empty,
    };

    private bool HasError(string section) => Errors.All.Any(e => SectionOf(e.Field) == section);

    private ShopCategoryItem? CategoryOf(Guid? id) => _categories.FirstOrDefault(c => c.Id == id);

    private bool HasVisibleCategory(ShopProductInput input) => CategoryOf(input.CategoryId)?.Status == PublishStatus.Published;

    private void ChangeUnit(SaleUnit unit)
    {
        Input!.SaleUnit = unit;

        // The default step of half a metre makes no sense for pieces.
        if (unit == SaleUnit.Piece
            && PersianNumber.TryParse(Input.QuantityStep, out var step)
            && !decimal.IsInteger(step))
        {
            Input.QuantityStep = PersianNumber.Format(1);
        }
    }

    private void DropVariant(int place)
    {
        var dragged = _dragged;
        _dragged = _over = null;
        if (dragged is { } from && from != place)
        {
            MoveVariant(from, place);
        }
    }

    private void MoveVariant(int from, int to)
    {
        var variant = Input!.Variants[from];
        Input.Variants.RemoveAt(from);
        Input.Variants.Insert(to, variant);
        ForgetVariantErrors();
    }

    // Without a question, because it can be taken back.
    private void RemoveVariant(int index)
    {
        var variants = Input!.Variants;
        var variant = variants[index];
        variants.RemoveAt(index);
        ForgetVariantErrors();
        var name = string.IsNullOrWhiteSpace(variant.ColorName)
            ? L["Cms.Product.ColorNumber", FaDigits.ToPersian(index + 1)].Value
            : variant.ColorName;
        UndoNotice.Show(Snackbar, L, L["Cms.Product.ColorRemoved", name], () => InvokeAsync(() =>
        {
            if (!variants.Contains(variant))
            {
                variants.Insert(Math.Min(index, variants.Count), variant);
                ForgetVariantErrors();
                StateHasChanged();
            }
        }));
    }

    // An error belongs to a position, which now holds another colour.
    private void ForgetVariantErrors() => Errors.ClearAll(VariantsPrefix);
}
