using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class CategoryEdit
{
    private const string ListAddress = "/shop/categories";

    private ShopCategoryInput? _input;
    private RichTextEditor? _description;
    private string? _loadError;
    private string? _wrongField;
    private string? _fieldError;
    private bool _busy;
    private bool _uploading;

    /// <summary>Null on the page for a new category.</summary>
    [Parameter]
    public Guid? Id { get; set; }

    private string Title => Id is null ? L["Cms.Category.NewTitle"] : L["Cms.Category.EditTitle"];

    protected override async Task OnInitializedAsync()
    {
        if (Id is not { } id)
        {
            _input = new ShopCategoryInput();
            return;
        }

        var result = await CategoryService.GetAsync(id, CancellationToken.None);
        if (result.IsSuccess)
        {
            _input = result.Value;
        }
        else
        {
            _loadError = L[result.Error!.MessageKey];
        }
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
            var result = await CategoryService.SaveAsync(Id, _input, CancellationToken.None);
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
            L["Cms.Category.DeleteTitle"],
            L["Cms.Category.DeleteQuestion", _input!.Name ?? string.Empty],
            yesText: L["Cms.Form.Delete"],
            cancelText: L["Cms.Form.Cancel"]);
        if (confirmed != true || _busy)
        {
            return;
        }

        _busy = true;
        try
        {
            var result = await CategoryService.DeleteAsync(Id!.Value, CancellationToken.None);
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
        _wrongField = error.Details?.GetValueOrDefault(ShopCategoryService.ErrorField);
        _fieldError = message;
        Snackbar.Add(message, Severity.Error);
        if (_wrongField is not null)
        {
            await ScrollManager.ScrollIntoViewAsync($"[data-field={_wrongField}]", ScrollBehavior.Smooth);
        }
    }

    private bool IsWrong(string field) => _wrongField == field;
}
