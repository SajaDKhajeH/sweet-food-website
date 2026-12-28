using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class ProductReviewConfiguration : IEntityTypeConfiguration<ProductReview>
{
    public void Configure(EntityTypeBuilder<ProductReview> builder)
    {
        builder.ToTable("ProductReviews", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_ProductReviews_Rating", "[Rating] BETWEEN 1 AND 5");
            table.HasCheckConstraint("CK_ProductReviews_Fit", "[Fit] BETWEEN 1 AND 3");
            table.HasCheckConstraint(
                "CK_ProductReviews_Status",
                "([Status] IN (1, 2) AND [RejectReason] IS NULL) OR ([Status] = 3 AND [RejectReason] IS NOT NULL AND [RejectReason] BETWEEN 1 AND 4)");
        });
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Mobile).HasMaxLength(11).IsUnicode(false).IsRequired();
        builder.Property(r => r.Text).HasMaxLength(ReviewInput.TextMaxLength);
        builder.Property(r => r.DisplayName).HasMaxLength(ReviewInput.NameMaxLength);
        builder.Property(r => r.Reply).HasMaxLength(ReviewReplyInput.TextMaxLength);
        builder.Property(r => r.RowVersion).IsRowVersion();

        builder.HasOne<OrderLine>()
            .WithMany()
            .HasForeignKey(r => new { r.TenantId, r.OrderLineId })
            .HasPrincipalKey(l => new { l.TenantId, l.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // What was ordered cannot be deleted either.
        builder.HasOne<ShopProduct>()
            .WithMany()
            .HasForeignKey(r => new { r.TenantId, r.ProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Decides between two forms that arrive at once.
        builder.HasIndex(r => new { r.TenantId, r.ProductId, r.Mobile }).IsUnique();

        // The stars of all products, the summary of one and its newest reviews, without the texts.
        builder.HasIndex(r => new { r.TenantId, r.Status, r.ProductId, r.WrittenAt }).IncludeProperties(r => new { r.Rating, r.Fit });
    }
}
