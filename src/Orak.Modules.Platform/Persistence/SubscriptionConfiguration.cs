using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;

namespace Orak.Modules.Platform.Persistence;

internal sealed class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> builder)
    {
        builder.ToTable("Subscriptions", Schemas.Platform, table =>
            table.HasCheckConstraint("CK_Subscriptions_Status", "[Status] IN (1, 2, 3, 4, 5)"));
        builder.HasKey(s => s.Id);

        builder.HasOne<Tenant>().WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Plan>().WithMany().HasForeignKey(s => s.PlanId).OnDelete(DeleteBehavior.NoAction);

        // One current subscription per tenant.
        builder.HasIndex(s => s.TenantId).IsUnique();
        builder.HasIndex(s => new { s.Status, s.CurrentPeriodEnd });
    }
}
