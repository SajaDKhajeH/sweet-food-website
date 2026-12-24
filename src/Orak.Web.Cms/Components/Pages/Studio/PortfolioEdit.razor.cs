using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Studio;

public sealed partial class PortfolioEdit
{
    private RichTextEditor? _body;
    private IReadOnlyList<OfferingChoice> _offerings = [];
    private IReadOnlyList<FilmItem> _films = [];
    private List<Guid> _images = [];

    // As it is stored, while the fields change.
    private string _path = string.Empty;

    protected override string List => "/studio/portfolio";

    protected override PublishStatus Status
    {
        get => Input!.Status;
        set => Input!.Status = value;
    }

    protected override string? NameOf(PortfolioItemInput input) => input.Title;

    protected override string PathOf(PortfolioItemInput input) => StudioPath.Work + SiteAddress.SlugOf(input.Slug, input.Title);

    protected override (string Title, string Question) AskToDelete(string name) =>
        (L["Cms.Work.DeleteTitle"], L["Cms.Work.DeleteQuestion", name]);

    protected override async Task<Result> PrepareAsync()
    {
        _offerings = await Offers.ListChoicesAsync(CancellationToken.None);
        var films = await Films.ListAsync(CancellationToken.None);
        _films = films.IsSuccess ? [.. films.Value.Where(f => f.IsPublic)] : [];
        return films;
    }

    protected override Task<Result<PortfolioItemInput>> StartAsync()
    {
        // Changed in place, so that the form notices a new picture.
        var input = new PortfolioItemInput { ImageIds = _images = [] };
        return Task.FromResult(Result.Success(input));
    }

    protected override async Task<Result<PortfolioItemInput>> ReadAsync(Guid id)
    {
        var work = await Works.GetAsync(id, CancellationToken.None);
        if (work.IsSuccess)
        {
            work.Value.ImageIds = _images = [.. work.Value.ImageIds];
            _path = PathOf(work.Value);
        }

        return work;
    }

    protected override async Task<Result> StoreAsync(PortfolioItemInput input)
    {
        input.BodyHtml = await _body!.ReadAsync();
        return await Works.SaveAsync(Id, input, CancellationToken.None);
    }

    protected override Task<Result> RemoveAsync(Guid id) => Works.DeleteAsync(id, CancellationToken.None);

    private string OfferingName(Guid? id) => id is null
        ? L["Cms.Studio.NoOffering"]
        : FaDigits.ToPersian(_offerings.FirstOrDefault(o => o.Id == id)?.Title ?? L["Cms.Studio.OldOffering"]);

    private string FilmName(Guid? id) => id is null
        ? L["Cms.Work.NoFilm"]
        : FaDigits.ToPersian(_films.FirstOrDefault(f => f.Id == id)?.Title ?? string.Empty);
}
