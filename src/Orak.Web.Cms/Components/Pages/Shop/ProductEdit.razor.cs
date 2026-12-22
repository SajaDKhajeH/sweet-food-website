using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class ProductEdit
{
    private const string ListAddress = "/shop/products";
    private const int NumberMaxLength = 20;

    private ShopProductInput? _input;
    private IReadOnlyList<ShopCategoryItem>? _categories;
    private RichTextEditor? _description;
    private string? _loadError;
    private string? _wrongField;
    private string? _fieldError;
    private bool _busy;
    private bool _uploading;

    /// <summary>Null on the page for a new product.</summary>
    [Parameter]
    public Guid? Id { get; set; }

    private string Title => Id is null ? L["Cms.Product.NewTitle"] : L["Cms.Product.EditTitle"];

    /// <summary>One thing at a time: everything on the page shares one database context.</summary>
    private bool IsBusy => _busy || _uploading;

    protected override async Task OnInitializedAsync()
    {
        var categories = await CategoryService.ListAsync(CancellationToken.None);
        if (!categories.IsSuccess)
        {
            _loadError = L[categories.Error!.MessageKey];
            return;
        }

        _categories = categories.Value;
        if (Id is not { } id)
        {
            _input = new ShopProductInput();
            return;
        }

        var product = await ProductService.GetAsync(id, CancellationToken.None);
        if (product.IsSuccess)
        {
            _input = product.Value;
        }
        else
        {
            _loadError = L[product.Error!.MessageKey];
        }
    }

    private static string Field(int variant, string property) => ShopProductService.VariantField(variant, property);

    private void ChangeUnit(SaleUnit unit)
    {
        _input!.SaleUnit = unit;

        // The default step of half a metre makes no sense for pieces.
        if (unit == SaleUnit.Piece
            && PersianNumber.TryParse(_input.QuantityStep, out var step)
            && !decimal.IsInteger(step))
        {
            _input.QuantityStep = PersianNumber.Format(1);
        }
    }

    private void MoveVariant(int from, int to)
    {
        var variants = _input!.Variants;
        (variants[from], variants[to]) = (variants[to], variants[from]);

        // An error belongs to a position, which now holds another colour.
        _wrongField = _fieldError = null;
    }

    private async Task SaveAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _wrongField = _fieldError = null;
        try
        {
            _input!.DescriptionHtml = await _description!.ReadAsync();

            // Finished even if the page is closed meanwhile: the user has pressed the button.
            var result = await ProductService.SaveAsync(Id, _input, CancellationToken.None);
            if (result.IsSuccess)
            {
                Snackbar.Add(L["Cms.Form.Saved"].Value, Severity.Success);
                Navigation.NavigateTo(ListAddress);
            }
            else
            {
                await ShowErrorAsync(result.Error!);
            }
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task DeleteAsync()
    {
        var confirmed = await Dialogs.ShowMessageBoxAsync(
            L["Cms.Product.DeleteTitle"],
            L["Cms.Product.DeleteQuestion", _input!.Name ?? string.Empty],
            yesText: L["Cms.Form.Delete"],
            cancelText: L["Cms.Form.Cancel"]);
        if (confirmed != true || _busy)
        {
            return;
        }

        _busy = true;
        try
        {
            var result = await ProductService.DeleteAsync(Id!.Value, CancellationToken.None);
            if (result.IsSuccess)
            {
                Snackbar.Add(L["Cms.Form.Deleted"].Value, Severity.Success);
                Navigation.NavigateTo(ListAddress);
            }
            else
            {
                await ShowErrorAsync(result.Error!);
            }
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task ShowErrorAsync(Error error)
    {
        var message = L[error.MessageKey].Value;
        _wrongField = error.Details?.GetValueOrDefault(ShopProductService.ErrorField);
        _fieldError = message;
        Snackbar.Add(message, Severity.Error);
        if (_wrongField is not null)
        {
            await ScrollManager.ScrollIntoViewAsync($"[data-field={_wrongField}]", ScrollBehavior.Smooth);
        }
    }

    private bool IsWrong(string field) => _wrongField == field;

    private bool IsWrong(int variant, string property) => IsWrong(Field(variant, property));
}
