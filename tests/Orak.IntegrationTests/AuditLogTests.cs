using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-PLT-01")]
public sealed class AuditLogTests(PlatformEntitiesTests.Database database)
    : IClassFixture<PlatformEntitiesTests.Database>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void Record(TenantSession session, Guid entityId, IReadOnlyDictionary<string, string>? details = null) =>
        session.Services.GetRequiredService<IAuditService>()
            .Record(new AuditEntry("Sample.Changed", "Sample", entityId, details));

    private async Task<List<AuditLog>> Stored(Guid entityId)
    {
        await using var session = database.Host.Open();
        return await session.Db.Set<AuditLog>().AsNoTracking().Where(a => a.EntityId == entityId).ToListAsync(Ct);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Record_ThenSave_PersistsActorTimeAndContextTenant(bool inTenantScope)
    {
        var tenant = inTenantScope ? Guid.CreateVersion7() : (Guid?)null;
        var actor = Guid.CreateVersion7();
        var entityId = Guid.CreateVersion7();
        database.Host.User.UserId = actor;
        try
        {
            // No role and no platform scope: tenant users, logins and commands must all be auditable.
            await using var session = database.Host.Open(tenant);
            Record(session, entityId, new Dictionary<string, string> { ["field"] = "value" });
            await session.Db.SaveChangesAsync(Ct);
        }
        finally
        {
            database.Host.User.UserId = null;
        }

        var entry = (await Stored(entityId)).ShouldHaveSingleItem();
        entry.TenantId.ShouldBe(tenant);
        entry.ActorUserId.ShouldBe(actor);
        entry.At.ShouldBe(database.Host.Clock.GetUtcNow());
        entry.Action.ShouldBe("Sample.Changed");
        entry.EntityType.ShouldBe("Sample");
        entry.DetailsJson.ShouldBe("""{"field":"value"}""");
        entry.IpHash.ShouldBeNull();
    }

    [Fact]
    public async Task Record_WithoutDetails_StoresAnEmptyObject()
    {
        var entityId = Guid.CreateVersion7();
        await using (var session = database.Host.Open())
        {
            Record(session, entityId);
            await session.Db.SaveChangesAsync(Ct);
        }

        (await Stored(entityId)).ShouldHaveSingleItem().DetailsJson.ShouldBe("{}");
    }

    [Fact]
    public async Task Record_WithoutAnEntityId_StoresNull()
    {
        var action = $"Sample.{Guid.NewGuid():N}";
        await using (var session = database.Host.Open())
        {
            session.Services.GetRequiredService<IAuditService>().Record(new AuditEntry(action, "Sample", null));
            await session.Db.SaveChangesAsync(Ct);
        }

        await using var verification = database.Host.Open();
        var entry = await verification.Db.Set<AuditLog>().AsNoTracking().SingleAsync(a => a.Action == action, Ct);
        entry.EntityId.ShouldBeNull();
    }

    [Fact]
    public async Task Record_WithoutSave_WritesNothing()
    {
        var entityId = Guid.CreateVersion7();
        await using (var session = database.Host.Open())
        {
            Record(session, entityId);
        }

        (await Stored(entityId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Record_InARolledBackTransaction_WritesNothing()
    {
        var entityId = Guid.CreateVersion7();
        await using (var session = database.Host.Open())
        {
            await using var transaction = await session.Db.Database.BeginTransactionAsync(Ct);
            Record(session, entityId);
            await session.Db.SaveChangesAsync(Ct);
            await transaction.RollbackAsync(Ct);
        }

        (await Stored(entityId)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task ChangingAnEntry_EvenAsSuperAdminInPlatformScope_Throws(EntityState state)
    {
        var entityId = Guid.CreateVersion7();
        await using (var session = database.Host.Open())
        {
            Record(session, entityId);
            await session.Db.SaveChangesAsync(Ct);
        }

        database.Host.User.Role = Roles.SuperAdmin;
        try
        {
            await using var session = database.Host.Open();
            using var platform = session.Services.GetRequiredService<IPlatformOperationScope>().Begin();
            var entry = await session.Db.Set<AuditLog>().SingleAsync(a => a.EntityId == entityId, Ct);
            if (state == EntityState.Modified)
            {
                session.Db.Entry(entry).Property(a => a.Action).CurrentValue = "Sample.Rewritten";
            }
            else
            {
                session.Db.Remove(entry);
            }

            var failure = await Should.ThrowAsync<InvalidOperationException>(() => session.Db.SaveChangesAsync(Ct));
            failure.Message.ShouldContain("append-only");
        }
        finally
        {
            database.Host.User.Role = null;
        }

        (await Stored(entityId)).ShouldHaveSingleItem().Action.ShouldBe("Sample.Changed");
    }
}
