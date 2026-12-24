using Microsoft.EntityFrameworkCore;
using Orak.Modules.Bakery;
using Orak.Modules.Content;
using Orak.Modules.CookingTeacher;
using Orak.Modules.Forms;
using Orak.Modules.Identity;
using Orak.Modules.Media;
using Orak.Modules.Platform;
using Orak.Modules.Shop;
using Orak.Modules.Studio;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;

namespace Orak.ArchitectureTests;

[Trait("Feature", "F-FND-05")]
public sealed class ModelRuleTests
{
    private static OrakDbContext CreateProductionModelContext() => new(
        new DbContextOptionsBuilder<OrakDbContext>().UseSqlServer("Server=unused").Options,
        new TenantContext(),
        new OrakModelOptions(
        [
            PlatformModuleRegistration.Assembly,
            IdentityModuleRegistration.Assembly,
            MediaModuleRegistration.Assembly,
            ContentModuleRegistration.Assembly,
            FormsModuleRegistration.Assembly,
            BakeryModuleRegistration.Assembly,
            CookingTeacherModuleRegistration.Assembly,
            ShopModuleRegistration.Assembly,
            StudioModuleRegistration.Assembly,
        ]));

    [Fact]
    public void Entities_WithTenantId_AreClassified()
    {
        using var db = CreateProductionModelContext();

        ModelRules.UnclassifiedTenantEntities(db.Model).ShouldBeEmpty();
    }

    [Fact]
    public void TenantOwnedEntities_HaveTenantIndexes()
    {
        using var db = CreateProductionModelContext();

        ModelRules.MissingTenantIndexes(db.Model).ShouldBeEmpty();
    }

    [Fact]
    public void Rules_DeliberateViolations_AreReported()
    {
        var builder = new ModelBuilder();
        builder.Entity<Unclassified>().Property(e => e.TenantId);
        builder.Entity<Unindexed>(e =>
        {
            e.Property(x => x.TenantId);
            e.Property(x => x.Name);
            e.HasIndex(x => x.Name).IsUnique();
        });

        ModelRules.UnclassifiedTenantEntities(builder.Model).ShouldBe([nameof(Unclassified)]);
        ModelRules.MissingTenantIndexes(builder.Model).Count().ShouldBe(2);
    }

    private sealed class Unclassified
    {
        public Guid Id { get; set; }

        public Guid TenantId { get; set; }
    }

    private sealed class Unindexed : ITenantOwned
    {
        public Guid Id { get; set; }

        public Guid TenantId { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}
