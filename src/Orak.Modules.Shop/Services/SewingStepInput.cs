using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>What the shop tells the buyer about a stage of a garment.</summary>
public sealed class SewingStepInput
{
    public const int NoteMaxLength = CatalogFields.TextMaxLength;

    /// <summary>A step is a few pictures, not an album.</summary>
    public const int MaxPhotos = 6;

    /// <summary>Which one was reached. Never changes afterwards.</summary>
    public SewingStage? Stage { get; set; }

    /// <summary>The buyer reads it.</summary>
    public string? Note { get; set; }

    /// <summary>Of <see cref="Media.Services.IPrivateImages"/>, in the order they are shown.</summary>
    public IList<Guid> Photos { get; set; } = [];

    /// <summary>Of the step that is being edited; null for a new one.</summary>
    public byte[]? Version { get; set; }
}
