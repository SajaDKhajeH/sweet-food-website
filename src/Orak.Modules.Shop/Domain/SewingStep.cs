using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>
/// That a garment of an order reached a stage. When and by whom are the audit fields. The furthest one says where the
/// garment is now; that is stored nowhere else.
/// </summary>
internal sealed class SewingStep : Entity, ITenantOwned
{
    private SewingStep()
    {
    }

    public SewingStep(Guid orderLineId, SewingStage stage)
    {
        OrderLineId = orderLineId;
        Stage = stage;
    }

    public Guid TenantId { get; private set; }

    public Guid OrderLineId { get; private set; }

    public SewingStage Stage { get; private set; }

    /// <summary>For the buyer.</summary>
    public string? Note { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public ICollection<SewingPhoto> Photos { get; } = [];

    /// <param name="note">For the buyer; null without one.</param>
    /// <param name="photos">Private images of the media module, each once, in the order they are shown.</param>
    /// <returns>The new ones of them.</returns>
    public IReadOnlyList<SewingPhoto> Tell(string? note, IReadOnlyList<Guid> photos)
    {
        Note = note;
        foreach (var gone in Photos.Where(p => !photos.Contains(p.MediaAssetId)).ToList())
        {
            Photos.Remove(gone);
        }

        var added = new List<SewingPhoto>();
        foreach (var (i, asset) in photos.Index())
        {
            if (Photos.SingleOrDefault(p => p.MediaAssetId == asset) is not { } photo)
            {
                photo = new SewingPhoto(asset);
                Photos.Add(photo);
                added.Add(photo);
            }

            photo.MoveTo(i + 1);
        }

        return added;
    }
}
