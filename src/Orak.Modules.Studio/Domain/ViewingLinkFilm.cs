using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>A film that a link shows, and how often it was opened.</summary>
internal sealed class ViewingLinkFilm : Entity, ITenantOwned
{
    private ViewingLinkFilm()
    {
    }

    internal ViewingLinkFilm(Guid filmId, int sortOrder) => (FilmId, SortOrder) = (filmId, sortOrder);

    public Guid TenantId { get; private set; }

    public Guid LinkId { get; private set; }

    public Guid FilmId { get; private set; }

    public int SortOrder { get; private set; }

    public int ViewCount { get; private set; }

    public DateTimeOffset? LastViewedAt { get; private set; }
}
