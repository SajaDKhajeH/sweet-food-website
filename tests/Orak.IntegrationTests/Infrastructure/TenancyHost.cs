using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Time.Testing;
using Orak.Modules.Bakery;
using Orak.Modules.Content;
using Orak.Modules.CookingTeacher;
using Orak.Modules.Forms;
using Orak.Modules.Identity;
using Orak.Modules.Identity.Services;
using Orak.Modules.Media;
using Orak.Modules.Platform;
using Orak.Modules.Shop;
using Orak.Modules.Studio;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>The persistence stack as a host composes it, plus the sample entities of this assembly.</summary>
internal sealed class TenancyHost : IAsyncDisposable, IDisposable
{
    private readonly ServiceProvider _services;

    /// <param name="includeSamples">
    /// False gives the production model, which is the one the migrations describe.
    /// </param>
    public TenancyHost(string connectionString, bool includeSamples = true)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Orak"] = connectionString })
            .Build());
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = Environments.Development });
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<ICurrentUser>(User);
        services.AddOrakPersistence(includeSamples ? ModelAssemblies : [.. ModelAssemblies.SkipLast(1)]);
        services.Configure<PlatformOptions>(o =>
        {
            o.PlatformDomain = "orak.localhost";
            o.CmsHost = "cms.orak.localhost";
        });
        services.Configure<StorageOptions>(o => o.Root = StorageRoot);
        services.Configure<PaymentOptions>(o => o.Provider = PaymentOptions.FakeProvider);
        services.AddPlatformModule();
        services.AddMediaModule();
        services.AddContentModule();
        services.AddFormsModule();
        services.AddShopModule();
        services.AddScoped<IPermissionGuard, PermissionGuard>();
        services.AddSingleton<IStaffNames, NoStaffNames>();
        _services = services.BuildServiceProvider(validateScopes: true);
    }

    public static System.Reflection.Assembly[] ModelAssemblies =>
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
        typeof(TenancyHost).Assembly,
    ];

    public string StorageRoot { get; } = Directory.CreateTempSubdirectory("orak-media-").FullName;

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.Zero));

    public TestUser User { get; } = new();

    /// <summary>A new DI scope, optionally already bound to a tenant.</summary>
    public TenantSession Open(Guid? tenantId = null)
    {
        var scope = _services.CreateAsyncScope();
        var tenantScope = tenantId is { } id
            ? scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(id)
            : null;
        return new TenantSession(scope, tenantScope);
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        Directory.Delete(StorageRoot, recursive: true);
    }

    public void Dispose()
    {
        _services.Dispose();
        Directory.Delete(StorageRoot, recursive: true);
    }
}

internal sealed class TenantSession(AsyncServiceScope scope, IDisposable? tenantScope) : IAsyncDisposable
{
    public OrakDbContext Db { get; } = scope.ServiceProvider.GetRequiredService<OrakDbContext>();

    public IServiceProvider Services => scope.ServiceProvider;

    public async ValueTask DisposeAsync()
    {
        tenantScope?.Dispose();
        await scope.DisposeAsync();
    }
}

internal sealed class TestUser : ICurrentUser
{
    public Guid? UserId { get; set; }

    public string? Role { get; set; }

    public bool IsInRole(string role) => Role == role;
}

/// <summary>The accounts are those of the identity module, which this host does without.</summary>
internal sealed class NoStaffNames : IStaffNames
{
    public Task<IReadOnlyDictionary<Guid, string>> FindAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
}
