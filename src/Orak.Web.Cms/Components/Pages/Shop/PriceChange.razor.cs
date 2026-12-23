using MudBlazor;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>New prices for many products: what should happen, what that means for each, and only then it is stored.</summary>
public sealed partial class PriceChange
{
    private readonly PriceChangeInput _input = new();
    private readonly HashSet<Guid> _chosen = [];
    private IReadOnlyList<ShopCategoryItem>? _categories;

    // Null until somebody asked for the preview.
    private IReadOnlyList<PriceChangeItem>? _items;

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        LoadError = null;
        var categories = await CategoryService.ListAsync(CancellationToken.None);
        (_categories, LoadError) = categories.IsSuccess
            ? (categories.Value, (string?)null)
            : (null, L[categories.Error!.MessageKey].Value);
    }

    private Task PreviewAsync() => RunAsync(async () =>
    {
        Forget();
        var preview = await PriceService.PreviewAsync(_input, CancellationToken.None);
        if (preview.IsSuccess)
        {
            _items = preview.Value;
            _chosen.UnionWith(_items.Select(i => i.Id));
        }

        return preview;
    });

    private async Task ApplyAsync()
    {
        var items = _items!.Where(i => _chosen.Contains(i.Id)).ToList();
        if (await ConfirmDialog.AskAsync(
                Dialogs, L["Cms.Prices.Title"], L["Cms.Prices.Question", FaDigits.ToPersian(items.Count)], L["Cms.Prices.Apply"])
            && await RunAsync(() => PriceService.ApplyAsync(items, CancellationToken.None)))
        {
            Snackbar.Add(L["Cms.Prices.Done", FaDigits.ToPersian(items.Count)], Severity.Success);
            Navigation.NavigateTo(Lists.Of("/shop/products"));
        }
        else if (Errors.All.Count > 0)
        {
            // The prices on the screen are not the stored ones any more.
            Forget();
        }
    }

    /// <summary>The preview belongs to what was asked before.</summary>
    private void Forget()
    {
        _items = null;
        _chosen.Clear();
    }

    private void Choose(Guid id)
    {
        if (!_chosen.Remove(id))
        {
            _chosen.Add(id);
        }
    }

    private void ChooseAll()
    {
        if (_chosen.Count == _items!.Count)
        {
            _chosen.Clear();
        }
        else
        {
            _chosen.UnionWith(_items.Select(i => i.Id));
        }
    }

    private string CategoryName(Guid? id) =>
        id is null ? L["Cms.Prices.AllProducts"] : FaDigits.ToPersian(_categories!.First(c => c.Id == id).Name);

    private string RoundingName(int toman) =>
        toman == 1 ? L["Cms.Prices.NoRounding"] : L["Shop.Price.Amount", PersianNumber.Format(toman)];
}
