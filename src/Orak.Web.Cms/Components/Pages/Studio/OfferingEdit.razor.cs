using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Studio;

public sealed partial class OfferingEdit
{
    private RichTextEditor? _body;

    // As it is stored, while the fields change.
    private string _path = string.Empty;

    protected override string List => "/studio/services";

    protected override PublishStatus Status
    {
        get => Input!.Status;
        set => Input!.Status = value;
    }

    protected override string? NameOf(OfferingInput input) => input.Title;

    protected override string PathOf(OfferingInput input) => StudioPath.Offering + SiteAddress.SlugOf(input.Slug, input.Title);

    protected override (string Title, string Question) AskToDelete(string name) =>
        (L["Cms.Offering.DeleteTitle"], L["Cms.Offering.DeleteQuestion", name]);

    protected override async Task<Result<OfferingInput>> ReadAsync(Guid id)
    {
        var offering = await Offers.GetAsync(id, CancellationToken.None);
        _path = offering.IsSuccess ? PathOf(offering.Value) : string.Empty;
        return offering;
    }

    protected override async Task<Result> StoreAsync(OfferingInput input)
    {
        input.BodyHtml = await _body!.ReadAsync();
        return await Offers.SaveAsync(Id, input, CancellationToken.None);
    }

    protected override Task<Result> RemoveAsync(Guid id) => Offers.DeleteAsync(id, CancellationToken.None);
}
