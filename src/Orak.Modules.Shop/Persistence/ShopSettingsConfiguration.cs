using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class ShopSettingsConfiguration : IEntityTypeConfiguration<ShopSettings>
{
    public void Configure(EntityTypeBuilder<ShopSettings> builder)
    {
        builder.ToTable("ShopSettings", Schemas.Shop);
        builder.HasKey(s => s.Id);

        builder.Property(s => s.HeroTitle).HasMaxLength(200);
        builder.Property(s => s.HeroText).HasMaxLength(500);

        builder.HasIndex(s => s.TenantId).IsUnique();
    }
}
