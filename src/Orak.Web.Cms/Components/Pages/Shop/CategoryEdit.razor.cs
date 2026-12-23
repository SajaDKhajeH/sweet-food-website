using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class CategoryEdit
{
    private RichTextEditor? _description;

    // As it is stored, while the fields change.
    private string _path = string.Empty;

    protected override string List => "/shop/categories";

    protected override PublishStatus Status
    {
        get => Input!.Status;
        set => Input!.Status = value;
    }

    protected override string? NameOf(ShopCategoryInput input) => input.Name;

    protected override string PathOf(ShopCategoryInput input) => ShopPath.Category + SiteAddress.SlugOf(input.Slug, input.Name);

    protected override (string Title, string Question) AskToDelete(string name) =>
        (L["Cms.Category.DeleteTitle"], L["Cms.Category.DeleteQuestion", name]);

    protected override async Task<Result<ShopCategoryInput>> ReadAsync(Guid id)
    {
        var category = await CategoryService.GetAsync(id, CancellationToken.None);
        _path = category.IsSuccess ? PathOf(category.Value) : string.Empty;
        return category;
    }

    protected override async Task<Result> StoreAsync(ShopCategoryInput input)
    {
        input.DescriptionHtml = await _description!.ReadAsync();
        return await CategoryService.SaveAsync(Id, input, CancellationToken.None);
    }

    protected override Task<Result> RemoveAsync(Guid id) => CategoryService.DeleteAsync(id, CancellationToken.None);
}
