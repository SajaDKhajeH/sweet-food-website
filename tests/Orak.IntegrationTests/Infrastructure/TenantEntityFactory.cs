using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Orak.Modules.Content.Domain;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Studio.Domain;
using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>
/// Builds a valid instance of any tenant-owned or append-only entity from model metadata, including required
/// parents. An entity whose CHECK constraints need more than this gets an entry in Customizations.
/// </summary>
internal static class TenantEntityFactory
{
    private static readonly Dictionary<Type, Action<object>> Customizations = new()
    {
        // ISJSON check constraints.
        [typeof(AuditLog)] = e => SetEmptyJson(e, nameof(AuditLog.DetailsJson)),
        [typeof(SiteSettings)] = e =>
            SetEmptyJson(e, nameof(SiteSettings.SocialLinksJson), nameof(SiteSettings.ThemeTokensJson)),

        // Greater than zero.
        [typeof(ShopProduct)] = e =>
        {
            foreach (var property in new[]
            {
                nameof(ShopProduct.UnitPriceRial), nameof(ShopProduct.MinQuantity), nameof(ShopProduct.QuantityStep),
            })
            {
                typeof(ShopProduct).GetProperty(property)!.SetValue(e, 1m);
            }
        },
        [typeof(OutboxMessage)] = e => SetEmptyJson(e, nameof(OutboxMessage.Body)),
        [typeof(LengthGuide)] = e => SetEmptyJson(e, nameof(LengthGuide.NumbersJson)),
        [typeof(SizeChart)] = e => SetEmptyJson(e, nameof(SizeChart.RowsJson)),
        [typeof(OrderLine)] = e => typeof(OrderLine).GetProperty(nameof(OrderLine.Quantity))!.SetValue(e, 1m),
        [typeof(Discount)] = e => typeof(Discount).GetProperty(nameof(Discount.Value))!.SetValue(e, 1m),
        [typeof(DiscountTier)] = e =>
        {
            typeof(DiscountTier).GetProperty(nameof(DiscountTier.FromQuantity))!.SetValue(e, 1m);
            typeof(DiscountTier).GetProperty(nameof(DiscountTier.Percent))!.SetValue(e, 1m);
        },
        [typeof(ProductReview)] = e => typeof(ProductReview).GetProperty(nameof(ProductReview.Rating))!.SetValue(e, 1),
        [typeof(OrderReturnLine)] = e => typeof(OrderReturnLine).GetProperty(nameof(OrderReturnLine.Quantity))!.SetValue(e, 1m),

        // A film on our own server has a file.
        [typeof(Film)] = e =>
        {
            typeof(Film).GetProperty(nameof(Film.FileId))!.SetValue(e, Guid.NewGuid());
            typeof(Film).GetProperty(nameof(Film.FileBytes))!.SetValue(e, 1L);
        },
        [typeof(StudioSettings)] = e =>
        {
            SetEmptyJson(e, nameof(StudioSettings.FiguresJson));
            typeof(StudioSettings).GetProperty(nameof(StudioSettings.LinkDays))!.SetValue(e, 7);
        },
    };

    private static void SetEmptyJson(object entity, params string[] properties)
    {
        foreach (var property in properties)
        {
            entity.GetType().GetProperty(property)!.SetValue(entity, "{}");
        }
    }

    public static object Add(DbContext db, IEntityType type)
    {
        var entity = Activator.CreateInstance(type.ClrType, nonPublic: true)!;
        var entry = db.Entry(entity);

        foreach (var property in type.GetProperties())
        {
            if (property.IsNullable || property.IsKey() || property.IsForeignKey()
                || property.Name == nameof(ITenantOwned.TenantId)
                || typeof(IAuditable).GetProperty(property.Name) is not null)
            {
                continue;
            }

            if (property.ClrType == typeof(string))
            {
                var value = Guid.NewGuid().ToString("N");
                entry.Property(property.Name).CurrentValue = value[..Math.Min(value.Length, property.GetMaxLength() ?? value.Length)];
            }
            else if (property.ClrType == typeof(Guid))
            {
                // An entity with two parents may need the same grandparent twice.
                entry.Property(property.Name).CurrentValue = Guid.NewGuid();
            }
            else if (property.ClrType.IsEnum)
            {
                entry.Property(property.Name).CurrentValue = Enum.GetValues(property.ClrType).GetValue(0);
            }
        }

        // Of a category and a product, a target has exactly one.
        foreach (var foreignKey in type.GetForeignKeys().Where(fk =>
            fk.IsRequired || (type.ClrType == typeof(DiscountTarget) && fk.PrincipalEntityType.ClrType == typeof(ShopProduct))))
        {
            var principal = db.Entry(Add(db, foreignKey.PrincipalEntityType));

            foreach (var (dependent, key) in foreignKey.Properties.Zip(foreignKey.PrincipalKey.Properties))
            {
                if (dependent.Name != nameof(ITenantOwned.TenantId))
                {
                    entry.Property(dependent.Name).CurrentValue = principal.Property(key.Name).CurrentValue;
                }
            }
        }

        if (Customizations.TryGetValue(type.ClrType, out var customize))
        {
            customize(entity);
        }

        db.Add(entity);
        return entity;
    }
}
