using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>Makes <c>localhost</c> the address of one tenant, without a database.</summary>
internal sealed class KnownHost(string siteName) : IDomainResolver
{
    public TenantInfo Tenant { get; } =
        new(Guid.CreateVersion7(), "sweet", siteName, Vertical.Bakery, TenantStatus.Active, null);

    public Task<TenantInfo?> ResolveAsync(string? host, CancellationToken ct) =>
        Task.FromResult(host == "localhost" ? Tenant : null);

    public static void Use(IWebHostBuilder builder) => new KnownHost("Sweet").AddTo(builder);

    public void AddTo(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services => services.AddSingleton<IDomainResolver>(this));
}
