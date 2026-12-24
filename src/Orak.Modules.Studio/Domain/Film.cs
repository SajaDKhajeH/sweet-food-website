using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>
/// A film of the studio. Unless it is public, only somebody with a <see cref="ViewingLink"/> to it sees it (ADR-0023).
/// </summary>
internal sealed class Film : Entity, ITenantOwned, IPlaced
{
    public Guid TenantId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public Guid? OfferingId { get; private set; }

    public FilmSource Source { get; private set; }

    /// <summary>The name of the file in the film store.</summary>
    public Guid? FileId { get; private set; }

    public long? FileBytes { get; private set; }

    /// <summary>The address of the player at the video service.</summary>
    public string? EmbedAddress { get; private set; }

    public int? DurationSeconds { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? CoverMediaId { get; private set; }

    /// <summary>Every visitor of the site may see it.</summary>
    public bool IsPublic { get; private set; }

    public int SortOrder { get; private set; }

    public string Label => Title;

    internal void Apply(FilmValues values)
    {
        Title = values.Title;
        Description = values.Description;
        OfferingId = values.OfferingId;
        Source = values.Source;
        FileId = values.FileId;
        FileBytes = values.FileBytes;
        EmbedAddress = values.EmbedAddress;
        DurationSeconds = values.DurationSeconds;
        CoverMediaId = values.CoverMediaId;
        IsPublic = values.IsPublic;
    }

    public void PlaceAt(int sortOrder) => SortOrder = sortOrder;
}
