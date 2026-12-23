using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class StorePageEdit
{
    private RichTextEditor? _body;

    // As it is stored, while the fields change.
    private string _path = string.Empty;

    protected override string List => "/shop/pages";

    protected override PublishStatus Status
    {
        get => Input!.Status;
        set => Input!.Status = value;
    }

    protected override string? NameOf(StorePageInput input) => input.Title;

    protected override string PathOf(StorePageInput input) => ShopPath.Page + SiteAddress.SlugOf(input.Slug, input.Title);

    protected override (string Title, string Question) AskToDelete(string name) =>
        (L["Cms.Page.DeleteTitle"], L["Cms.Page.DeleteQuestion", name]);

    protected override async Task<Result<StorePageInput>> ReadAsync(Guid id)
    {
        var page = await PageService.GetAsync(id, CancellationToken.None);
        _path = page.IsSuccess ? PathOf(page.Value) : string.Empty;
        return page;
    }

    protected override async Task<Result> StoreAsync(StorePageInput input)
    {
        input.BodyHtml = await _body!.ReadAsync();
        return await PageService.SaveAsync(Id, input, CancellationToken.None);
    }

    protected override Task<Result> RemoveAsync(Guid id) => PageService.DeleteAsync(id, CancellationToken.None);
}
