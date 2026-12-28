using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>What a buyer says about a product that arrived (F-SHP-67, ADR-0029). One for a product and a number.</summary>
internal sealed class ProductReview : Entity, ITenantOwned
{
    // For EF Core.
    private ProductReview()
    {
    }

    public ProductReview(Guid orderLineId, Guid productId, string mobile)
    {
        OrderLineId = orderLineId;
        ProductId = productId;
        Mobile = mobile;
    }

    public Guid TenantId { get; private set; }

    /// <summary>What was bought: it proves the purchase, and names the colour and the size.</summary>
    public Guid OrderLineId { get; private set; }

    public Guid ProductId { get; private set; }

    /// <summary>Of the order, canonical. Personal data: never shown, neither on the site nor to the staff.</summary>
    public string Mobile { get; private set; } = string.Empty;

    /// <summary>1 to 5.</summary>
    public int Rating { get; private set; }

    /// <summary>Plain text with the line breaks of the buyer.</summary>
    public string? Text { get; private set; }

    /// <summary>As the buyer wants to be called; null for no name.</summary>
    public string? DisplayName { get; private set; }

    /// <summary>Only of what has a size.</summary>
    public ReviewFit? Fit { get; private set; }

    public ReviewStatus Status { get; private set; }

    /// <summary>Exactly while it is rejected.</summary>
    public ReviewRejectReason? RejectReason { get; private set; }

    /// <summary>Of the shop; everybody reads it below the review.</summary>
    public string? Reply { get; private set; }

    /// <summary>When the buyer wrote or changed it. The audit fields also change with a decision of the staff.</summary>
    public DateTimeOffset WrittenAt { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    /// <summary>Has to be looked at again: otherwise a harmless text could be approved and then replaced.</summary>
    /// <returns>False when it says the same as before, so that nothing happens.</returns>
    public bool TryWrite(int rating, string? text, string? displayName, ReviewFit? fit, DateTimeOffset now)
    {
        if (Rating == rating && Text == text && DisplayName == displayName && Fit == fit)
        {
            return false;
        }

        (Rating, Text, DisplayName, Fit) = (rating, text, displayName, fit);
        (Status, RejectReason) = (ReviewStatus.Pending, null);
        WrittenAt = now;
        return true;
    }

    public void Approve() => (Status, RejectReason) = (ReviewStatus.Approved, null);

    public void Reject(ReviewRejectReason reason) => (Status, RejectReason) = (ReviewStatus.Rejected, reason);

    /// <param name="reply">Null takes it away.</param>
    public void Answer(string? reply) => Reply = reply;
}
