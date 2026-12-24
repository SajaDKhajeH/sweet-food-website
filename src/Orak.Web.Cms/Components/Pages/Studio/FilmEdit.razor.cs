using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Web.Cms.Components.Pages.Studio;

public sealed partial class FilmEdit
{
    private IReadOnlyList<OfferingChoice> _offerings = [];

    // Only what is stored can be watched.
    private Guid? _storedFile;

    protected override string List => "/studio/films";

    protected override string? NameOf(FilmInput input) => input.Title;

    protected override (string Title, string Question) AskToDelete(string name) =>
        (L["Cms.Film.DeleteTitle"], L["Cms.Film.DeleteQuestion", name]);

    protected override async Task<Result> PrepareAsync()
    {
        _offerings = await Offers.ListChoicesAsync(CancellationToken.None);
        return Result.Success();
    }

    protected override async Task<Result<FilmInput>> ReadAsync(Guid id)
    {
        var film = await FilmArchive.GetAsync(id, CancellationToken.None);
        _storedFile = film.IsSuccess ? film.Value.File?.Id : null;
        return film;
    }

    // Finished even if the page is closed meanwhile: the user has pressed the button.
    protected override async Task<Result> StoreAsync(FilmInput input) => await FilmArchive.SaveAsync(Id, input, CancellationToken.None);

    protected override Task<Result> RemoveAsync(Guid id) => FilmArchive.DeleteAsync(id, CancellationToken.None);

    private void ChangeSource(FilmSource source)
    {
        Input!.Source = source;
        Errors.Clear(nameof(FilmInput.File));
        Errors.Clear(nameof(FilmInput.EmbedAddress));
    }

    private string OfferingName(Guid? id) => id is null
        ? L["Cms.Studio.NoOffering"]
        : FaDigits.ToPersian(_offerings.FirstOrDefault(o => o.Id == id)?.Title ?? L["Cms.Studio.OldOffering"]);
}
