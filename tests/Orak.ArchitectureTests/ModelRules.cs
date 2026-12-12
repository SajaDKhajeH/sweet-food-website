using Microsoft.EntityFrameworkCore.Metadata;
using Orak.SharedKernel.Tenancy;

namespace Orak.ArchitectureTests;

internal static class ModelRules
{
    // MULTITENANCY.md §7: the user table has a nullable TenantId and explicit predicates instead.
    private const string UserEntity = "ApplicationUser";

    public static IEnumerable<string> UnclassifiedTenantEntities(IReadOnlyModel model) =>
        model.GetEntityTypes()
            .Where(e => e.FindProperty(nameof(ITenantOwned.TenantId)) is not null
                && !typeof(ITenantOwned).IsAssignableFrom(e.ClrType)
                && !typeof(IPlatformOwned).IsAssignableFrom(e.ClrType)
                && e.ClrType.Name != UserEntity)
            .Select(e => e.ClrType.Name);

    /// <summary>Tenant-owned tables need a tenant-prefixed key or index, and only tenant-scoped unique ones.</summary>
    public static IEnumerable<string> MissingTenantIndexes(IReadOnlyModel model)
    {
        foreach (var entity in model.GetEntityTypes().Where(e => typeof(ITenantOwned).IsAssignableFrom(e.ClrType)))
        {
            var keys = entity.GetKeys().Where(k => !k.IsPrimaryKey()).Select(k => k.Properties);
            var indexes = entity.GetIndexes().ToList();

            if (!keys.Concat(indexes.Select(i => i.Properties)).Any(StartsWithTenant))
            {
                yield return $"{entity.ClrType.Name}: no index starts with TenantId";
            }

            foreach (var index in indexes.Where(i => i.IsUnique && !StartsWithTenant(i.Properties)))
            {
                yield return $"{entity.ClrType.Name}: unique index is not tenant-scoped";
            }
        }
    }

    private static bool StartsWithTenant(IReadOnlyList<IReadOnlyProperty> properties) =>
        properties[0].Name == nameof(ITenantOwned.TenantId);
}
