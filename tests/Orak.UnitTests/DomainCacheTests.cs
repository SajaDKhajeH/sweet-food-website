using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.UnitTests;

[Trait("Feature", "F-DOM-01")]
public sealed class DomainCacheTests
{
    private const string Host = "parche.ir";

    [Fact]
    public void Set_WithAnAnswerFromBeforeTheTenantChanged_KeepsNothing()
    {
        using var cache = new DomainCache(TimeProvider.System);
        var tenant = new TenantInfo(Guid.CreateVersion7(), "parche", "Parche", Vertical.FabricShop, TenantStatus.Active, null, null);

        var version = cache.Version;
        cache.Forget(tenant.Id);
        cache.Set(Host, tenant, version);
        cache.TryGet(Host, out _).ShouldBeFalse();

        cache.Set(Host, tenant, cache.Version);
        cache.TryGet(Host, out var kept).ShouldBeTrue();
        kept.ShouldBe(tenant);
        cache.Forget(tenant.Id);
        cache.TryGet(Host, out _).ShouldBeFalse();
    }
}
