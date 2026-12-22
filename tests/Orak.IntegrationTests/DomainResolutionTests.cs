using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-DOM-01")]
public sealed class DomainResolutionTests(PlatformEntitiesTests.Database database, SqlServerFixture sql)
    : IClassFixture<PlatformEntitiesTests.Database>
{
    private const string PlatformDomain = "orak.localhost";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Tenant NewTenant() =>
        Tenant.Create("Sweet", $"t{Guid.NewGuid():N}", Vertical.Bakery).Value;

    private static string UniqueHost() => $"h{Guid.NewGuid():N}.example.ir";

    private async Task Save(Action<TenantSession> change)
    {
        await using var session = database.Host.Open();
        using var platform = session.Services.GetRequiredService<IPlatformOperationScope>().Begin();
        change(session);
        await session.Db.SaveChangesAsync(Ct);
    }

    // The transitions that lead to these states arrive with F-PLT-05, F-DOM-03 and F-DOM-04.
    private Task Add(
        Tenant tenant,
        string host,
        DomainStatus status = DomainStatus.Active,
        TenantStatus tenantStatus = TenantStatus.Active,
        bool primary = false,
        bool addTenant = true) => Save(session =>
        {
            if (addTenant)
            {
                session.Db.Add(tenant).Property(t => t.Status).CurrentValue = tenantStatus;
            }

            var domain = session.Db.Add(TenantDomain.ForPlatform(tenant, PlatformDomain));
            domain.Property(d => d.Hostname).CurrentValue = host;
            domain.Property(d => d.Kind).CurrentValue = DomainKind.Custom;
            domain.Property(d => d.Status).CurrentValue = status;
            domain.Property(d => d.IsPrimary).CurrentValue = primary;
        });

    private async Task<TenantInfo?> Resolve(string? host)
    {
        await using var session = database.Host.Open();
        return await session.Services.GetRequiredService<IDomainResolver>().ResolveAsync(host, Ct);
    }

    [Fact]
    public async Task Resolve_PlatformSubdomain_FindsItsTenant()
    {
        var tenant = NewTenant();
        await Save(session => session.Db.AddRange(tenant, TenantDomain.ForPlatform(tenant, PlatformDomain)));

        var found = (await Resolve($"{tenant.Slug.ToUpperInvariant()}.{PlatformDomain}.:5000")).ShouldNotBeNull();

        found.Id.ShouldBe(tenant.Id);
        found.Slug.ShouldBe(tenant.Slug);
        found.Vertical.ShouldBe(Vertical.Bakery);
        found.Status.ShouldBe(TenantStatus.PendingSetup);
        (await Resolve($"www.{tenant.Slug}.{PlatformDomain}")).ShouldBeNull();
    }

    [Theory]
    [InlineData(DomainStatus.PendingVerification)]
    [InlineData(DomainStatus.Verified)]
    [InlineData(DomainStatus.ProvisioningCertificate)]
    [InlineData(DomainStatus.Failed)]
    [InlineData(DomainStatus.Disabled)]
    public async Task Resolve_DomainThatIsNotActive_FindsNothing(DomainStatus status)
    {
        var host = UniqueHost();
        await Add(NewTenant(), host, status);

        (await Resolve(host)).ShouldBeNull();
    }

    [Theory]
    [InlineData(TenantStatus.PendingSetup, true)]
    [InlineData(TenantStatus.Active, true)]
    [InlineData(TenantStatus.Suspended, true)]
    [InlineData(TenantStatus.Archived, false)]
    public async Task Resolve_ByTenantStatus_OnlyArchivedFindsNothing(TenantStatus status, bool found)
    {
        var host = UniqueHost();
        await Add(NewTenant(), host, tenantStatus: status);

        (await Resolve(host))?.Status.ShouldBe(status);
        (await Resolve(host) is not null).ShouldBe(found);
    }

    // Nothing in the code creates such rows; a hand-made one must not take over a platform address.
    [Theory]
    [Trait("Feature", "F-DOM-02")]
    [InlineData(PlatformDomain)]
    [InlineData("cms." + PlatformDomain)]
    [InlineData("www." + PlatformDomain)]
    [InlineData("www.sweet." + PlatformDomain)]
    public async Task Resolve_PlatformAddressStoredAsAnActiveDomain_FindsNothing(string host)
    {
        await Add(NewTenant(), host);

        (await Resolve(host)).ShouldBeNull();
    }

    [Fact]
    public async Task Resolve_FoundHost_IsKeptForSixtySeconds()
    {
        var host = UniqueHost();
        await Add(NewTenant(), host);
        (await Resolve(host)).ShouldNotBeNull();

        await Save(session => session.Db.Set<TenantDomain>().Where(d => d.Hostname == host)
            .ExecuteUpdate(s => s.SetProperty(d => d.Status, DomainStatus.Disabled)));

        database.Host.Clock.Advance(TimeSpan.FromSeconds(59));
        (await Resolve(host)).ShouldNotBeNull();
        database.Host.Clock.Advance(TimeSpan.FromSeconds(2));
        (await Resolve(host)).ShouldBeNull();
    }

    [Fact]
    public async Task Resolve_UnknownHost_IsRememberedForFifteenSeconds()
    {
        var host = UniqueHost();
        (await Resolve(host)).ShouldBeNull();
        await Add(NewTenant(), host);

        database.Host.Clock.Advance(TimeSpan.FromSeconds(14));
        (await Resolve(host)).ShouldBeNull();
        database.Host.Clock.Advance(TimeSpan.FromSeconds(2));
        (await Resolve(host)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Save_HostOfAnotherTenant_Fails()
    {
        var host = UniqueHost();
        await Add(NewTenant(), host);

        var failure = await Should.ThrowAsync<DbUpdateException>(() => Add(NewTenant(), host));
        failure.InnerException.ShouldNotBeNull().Message.ShouldContain("IX_TenantDomains_Hostname");
    }

    [Fact]
    public async Task Save_SecondActivePrimary_FailsButAnInactiveOneDoesNot()
    {
        var tenant = NewTenant();
        await Add(tenant, UniqueHost(), primary: true);
        await Add(tenant, UniqueHost(), DomainStatus.Disabled, primary: true, addTenant: false);

        var failure = await Should.ThrowAsync<DbUpdateException>(
            () => Add(tenant, UniqueHost(), primary: true, addTenant: false));
        failure.InnerException.ShouldNotBeNull().Message.ShouldContain("IX_TenantDomains_TenantId_Primary");
    }

    [Fact]
    public async Task Request_TenantComesFromTheHostOnly()
    {
        var (a, b) = (NewTenant(), NewTenant());
        await using var app = PublicApp();
        await MigrateAsync(app);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Orak.Persistence.OrakDbContext>();
            using var platform = scope.ServiceProvider.GetRequiredService<IPlatformOperationScope>().Begin();
            db.AddRange(a, b, TenantDomain.ForPlatform(a, PlatformDomain), TenantDomain.ForPlatform(b, PlatformDomain));
            await db.SaveChangesAsync(Ct);
        }

        var hostA = $"{a.Slug}.{PlatformDomain}";
        var hostB = $"{b.Slug}.{PlatformDomain}";

        (await TenantOf(app, hostA)).ShouldBe(a.Id.ToString());
        (await TenantOf(app, hostB)).ShouldBe(b.Id.ToString());
        (await TenantOf(app, "unknown.example.ir")).ShouldBeNull();
        (await TenantOf(app, "cms." + PlatformDomain)).ShouldBeNull();
        (await TenantOf(app, PlatformDomain)).ShouldBeNull();

        // The sender is a trusted proxy here, and still cannot name another host.
        (await TenantOf(app, hostA, hostB)).ShouldBe(a.Id.ToString());
        (await TenantOf(app, "unknown.example.ir", hostB)).ShouldBeNull();
    }

    private static async Task MigrateAsync(WebApplicationFactory<PublicHost> app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Orak.Persistence.OrakDbContext>().Database.MigrateAsync(Ct);
    }

    /// <returns>The tenant id the request ran for, or null if the host was refused.</returns>
    private static async Task<string?> TenantOf(
        WebApplicationFactory<PublicHost> app, string host, string? forwarded = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://{host}/__test/tenant");
        if (forwarded is not null)
        {
            request.Headers.Add("X-Forwarded-Host", forwarded);
            request.Headers.Add("X-Original-Host", forwarded);
            request.Headers.Add("Forwarded", $"host={forwarded}");
        }

        var response = await app.CreateClient().SendAsync(request, Ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(Ct);
    }

    private WebApplicationFactory<PublicHost> PublicApp() => WebHosts.Host<PublicHost>(
        sql.ConnectionString(SqlServerFixture.UniqueName("hosts")),
        configure: builder =>
        {
            builder.UseSetting("TrustedProxies:0", "10.0.0.1");
            builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, TenantEndpoint>());
        });

    private sealed class TenantEndpoint : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.1");
                return following(context);
            });
            next(app);
            app.Run(context => context.Response.WriteAsync(
                context.RequestServices.GetRequiredService<ITenantContext>().TenantId?.ToString() ?? "none"));
        };
    }
}
