using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Content.Services;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>Makes <c>localhost</c> the address of one tenant, without a database.</summary>
internal sealed class KnownHost(SiteProfile site, FooterCredit? credit = null) : IDomainResolver, ISiteProfileReader, IMovedPageReader, IFooterCreditReader
{
    public TenantInfo Tenant { get; } =
        new(Guid.CreateVersion7(), "sweet", site.BusinessName, Vertical.Bakery, TenantStatus.Active, null);

    public Task<TenantInfo?> ResolveAsync(string? host, CancellationToken ct) =>
        Task.FromResult(host == "localhost" ? Tenant : null);

    public void Forget(Guid tenantId)
    {
    }

    public Task<SiteProfile> GetAsync(CancellationToken ct) => Task.FromResult(site);

    public static void Use(IWebHostBuilder builder) => new KnownHost(new SiteProfile("Sweet")).AddTo(builder);

    public void AddTo(IWebHostBuilder builder) => builder.ConfigureTestServices(services =>
    {
        services.AddSingleton<IDomainResolver>(this);
        services.AddSingleton<ISiteProfileReader>(this);
        services.AddSingleton<IMovedPageReader>(this);
        services.AddSingleton<IFooterCreditReader>(this);
    });

    public Task<FooterCredit?> FindAsync(CancellationToken ct) => Task.FromResult(credit);

    public Task<string?> FindAsync(string path, CancellationToken ct) => Task.FromResult<string?>(null);
}
