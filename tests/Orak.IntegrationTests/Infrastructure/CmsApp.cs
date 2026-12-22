using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Seeding;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Cms;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>A CMS host on its own migrated and seeded database, with one SuperAdmin.</summary>
internal sealed class CmsApp(WebApplicationFactory<CmsHost> app, FakeTimeProvider clock, Guid superAdminId)
    : IAsyncDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <param name="loginLimit">
    /// Requests to the login page per minute: high, so that only the tests of the limit meet it; null leaves
    /// the application's default.
    /// </param>
    public static async Task<CmsApp> StartAsync(
        SqlServerFixture sql,
        string? logPath = null,
        Action<IServiceCollection>? services = null,
        int? loginLimit = 1000,
        Action<IWebHostBuilder>? configure = null)
    {
        // Starts at the real time: the client's cookie container judges cookie expiry by it.
        var clock = new FakeTimeProvider(TimeProvider.System.GetUtcNow());
        var app = WebHosts.Host<CmsHost>(sql.ConnectionString(SqlServerFixture.UniqueName("login")), configure: builder =>
        {
            if (loginLimit is { } limit)
            {
                builder.UseSetting("RateLimits:LoginPerMinutePerIp", limit.ToString(CultureInfo.InvariantCulture));
            }

            configure?.Invoke(builder);
            if (logPath is not null)
            {
                builder.UseSetting("Logging:FilePath", logPath);
            }

            builder.ConfigureTestServices(collection =>
            {
                collection.AddSingleton<TimeProvider>(clock);
                collection.AddSingleton<IStartupFilter, RemoteAddressFilter>();
                services?.Invoke(collection);
            });
        });

        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Database.MigrateAsync(Ct);
        foreach (var seeder in scope.ServiceProvider.GetServices<IDataSeeder>())
        {
            await seeder.SeedAsync(Ct);
        }

        var created = await scope.ServiceProvider.GetRequiredService<SuperAdminCreator>()
            .CreateAsync(LoginForm.Mobile, "Sara Ahmadi", LoginForm.Password, Ct);

        return new CmsApp(app, clock, created.Value);
    }

    public FakeTimeProvider Clock => clock;

    public Guid SuperAdminId => superAdminId;

    // HTTPS, because a __Host- cookie is only ever sent over it.
    public HttpClient Client() => app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
    });

    // Tenant users have no production factory yet (F-PLT-05, F-IDN-07). Every user but a SuperAdmin belongs to
    // a tenant: the given one, or else one of their own.
    public async Task<Guid> CreateUser(
        string mobile,
        string role,
        bool isActive = true,
        string password = LoginForm.Password,
        bool mustChangePassword = false,
        string displayName = "Test User",
        TenantStatus tenantStatus = TenantStatus.Active,
        Guid? tenantId = null)
    {
        if (role != Roles.SuperAdmin)
        {
            tenantId ??= await CreateTenant(tenantStatus);
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = ApplicationUser.CreateSuperAdmin(mobile, displayName);
        (await users.CreateAsync(user, password)).Succeeded.ShouldBeTrue();
        (await users.AddToRoleAsync(user, role)).Succeeded.ShouldBeTrue();
        db.Entry(user).Property(u => u.TenantId).CurrentValue = tenantId;
        db.Entry(user).Property(u => u.IsActive).CurrentValue = isActive;
        db.Entry(user).Property(u => u.MustChangePassword).CurrentValue = mustChangePassword;
        await db.SaveChangesAsync(Ct);
        return user.Id;
    }

    // Tenants have no production factory either (F-PLT-05), and only Activate has a transition yet.
    public async Task<Guid> CreateTenant(TenantStatus status = TenantStatus.Active, Vertical vertical = Vertical.Bakery)
    {
        await using var scope = app.Services.CreateAsyncScope();
        using var platform = scope.ServiceProvider.GetRequiredService<IPlatformOperationScope>().Begin();
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();

        var tenant = Tenant.Create("Sweet", $"t{Guid.NewGuid():N}", vertical).Value;
        db.Add(tenant);
        if (status == TenantStatus.Active)
        {
            tenant.Activate(clock.GetUtcNow()).IsSuccess.ShouldBeTrue();
        }
        else
        {
            db.Entry(tenant).Property(t => t.Status).CurrentValue = status;
        }

        await db.SaveChangesAsync(Ct);
        return tenant.Id;
    }

    public async Task SetTenantStatus(Guid tenantId, TenantStatus status)
    {
        await using var scope = app.Services.CreateAsyncScope();
        using var platform = scope.ServiceProvider.GetRequiredService<IPlatformOperationScope>().Begin();
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();

        var tenant = await db.Set<Tenant>().SingleAsync(t => t.Id == tenantId, Ct);
        db.Entry(tenant).Property(t => t.Status).CurrentValue = status;
        await db.SaveChangesAsync(Ct);
    }

    public async Task<Guid> TenantOf(Guid userId) => (await Query(db => db.Set<ApplicationUser>()
        .AsNoTracking()
        .Where(u => u.Id == userId)
        .Select(u => u.TenantId)
        .SingleAsync(Ct))).ShouldNotBeNull();

    public async Task UpdateUser<TValue>(
        Guid userId,
        Expression<Func<ApplicationUser, TValue>> property,
        TValue value)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();

        var user = await db.Set<ApplicationUser>().SingleAsync(u => u.Id == userId, Ct);
        db.Entry(user).Property(property).CurrentValue = value;
        await db.SaveChangesAsync(Ct);
    }

    // The session inside the cookie that a response sets.
    public AuthenticationTicket Ticket(HttpResponseMessage response)
    {
        var value = LoginForm.AuthCookie(response).ShouldNotBeNull().Split(';')[0][(LoginForm.CookieName.Length + 1)..];
        return app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme)
            .TicketDataFormat.Unprotect(Uri.UnescapeDataString(value))
            .ShouldNotBeNull();
    }

    // A cookie holding the given session, as the holder of the server's keys would write it. Sent by hand.
    public (HttpClient Client, string Cookie) ClientWith(AuthenticationTicket ticket)
    {
        var value = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme)
            .TicketDataFormat.Protect(ticket);
        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
        return (client, $"{LoginForm.CookieName}={Uri.EscapeDataString(value)}");
    }

    public TimeSpan SecurityStampInterval =>
        app.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value.ValidationInterval;

    public async Task ChangeSecurityStamp(Guid userId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByIdAsync(userId.ToString())).ShouldNotBeNull();
        (await users.UpdateSecurityStampAsync(user)).Succeeded.ShouldBeTrue();
    }

    public async Task InScope(Func<IServiceProvider, Task> action)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await action(scope.ServiceProvider);
    }

    public async Task<T> Query<T>(Func<OrakDbContext, Task<T>> query)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<OrakDbContext>());
    }

    public Task<List<AuditLog>> LoginEntries() => Query(db => db.Set<AuditLog>()
        .AsNoTracking()
        .Where(a => a.Action.StartsWith("User.Login"))
        .ToListAsync(Ct));

    public Task<AuditLog> AuditEntry(string action) => Query(db => db.Set<AuditLog>()
        .AsNoTracking()
        .SingleAsync(a => a.Action == action, Ct));

    public ValueTask DisposeAsync() => app.DisposeAsync();
}
