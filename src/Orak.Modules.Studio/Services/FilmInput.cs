using Orak.Modules.Studio.Domain;

namespace Orak.Modules.Studio.Services;

/// <summary>The form of a film: stored values on the way out, whatever was typed on the way in.</summary>
public sealed class FilmInput
{
    public string? Title { get; set; }

    public string? Description { get; set; }

    public Guid? OfferingId { get; set; }

    public FilmSource Source { get; set; } = FilmSource.File;

    /// <summary>What <see cref="FilmService.UploadAsync"/> returned.</summary>
    public FilmFile? File { get; set; }

    /// <summary>The address of the player, or the HTML the service gives away.</summary>
    public string? EmbedAddress { get; set; }

    public Guid? CoverMediaId { get; set; }

    public bool IsPublic { get; set; }
}
