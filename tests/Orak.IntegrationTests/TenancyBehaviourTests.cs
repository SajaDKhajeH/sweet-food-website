using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.IntegrationTests.Sample;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-FND-04")]
public sealed class TenancyBehaviourTests(TenantIsolationTests.Database database)
    : IClassFixture<TenantIsolationTests.Database>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Insert_ParentAndChild_StampsTenantAndAuditFields()
    {
        var tenant = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        database.Host.User.UserId = userId;
        var note = new SampleNote { Title = "t", Lines = { new SampleNoteLine { Text = "l" } } };

        await using (var session = database.Host.Open(tenant))
        {
            session.Db.Add(note);
            await session.Db.SaveChangesAsync(Ct);
        }

        await using var read = database.Host.Open(tenant);
        var stored = await read.Db.Set<SampleNote>().Include(n => n.Lines).SingleAsync(n => n.Id == note.Id, Ct);
        stored.TenantId.ShouldBe(tenant);
        stored.Lines.ShouldHaveSingleItem().TenantId.ShouldBe(tenant);
        stored.CreatedAt.ShouldBe(database.Host.Clock.GetUtcNow());
        stored.CreatedBy.ShouldBe(userId);
        stored.UpdatedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Child_PointingAtForeignParent_IsRejectedByTheDatabase()
    {
        var foreignNote = new SampleNote { Title = "b" };
        await using (var b = database.Host.Open(Guid.CreateVersion7()))
        {
            b.Db.Add(foreignNote);
            await b.Db.SaveChangesAsync(Ct);
        }

        await using var a = database.Host.Open(Guid.CreateVersion7());
        a.Db.Add(new SampleNoteLine { NoteId = foreignNote.Id, Text = "x" });

        await Should.ThrowAsync<DbUpdateException>(() => a.Db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task BulkDelete_OnlyTouchesTheCurrentTenant()
    {
        var other = Guid.CreateVersion7();
        var note = new SampleNote { Title = "keep" };
        await using (var b = database.Host.Open(other))
        {
            b.Db.Add(note);
            await b.Db.SaveChangesAsync(Ct);
        }

        await using (var a = database.Host.Open(Guid.CreateVersion7()))
        {
            await a.Db.Set<SampleNote>().ExecuteDeleteAsync(Ct);
        }

        await using var read = database.Host.Open(other);
        (await read.Db.Set<SampleNote>().AnyAsync(n => n.Id == note.Id, Ct)).ShouldBeTrue();
    }

    [Fact]
    public async Task PlatformEntity_WriteWithoutPlatformOperation_Fails()
    {
        database.Host.User.Role = Roles.TenantOwner;
        await using var session = database.Host.Open(Guid.CreateVersion7());
        session.Db.Add(new SamplePlatformRecord { Name = "p" });

        await Should.ThrowAsync<TenantIsolationException>(() => session.Db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task PlatformEntity_InPlatformOperationOrBySuperAdmin_IsWritten()
    {
        database.Host.User.Role = null;
        await using (var session = database.Host.Open())
        {
            using var operation = session.Services.GetRequiredService<IPlatformOperationScope>().Begin();
            session.Db.Add(new SamplePlatformRecord { Name = "provisioned" });
            (await session.Db.SaveChangesAsync(Ct)).ShouldBe(1);
        }

        database.Host.User.Role = Roles.SuperAdmin;
        await using var admin = database.Host.Open();
        admin.Db.Add(new SamplePlatformRecord { Name = "by-admin" });
        (await admin.Db.SaveChangesAsync(Ct)).ShouldBe(1);
    }
}
