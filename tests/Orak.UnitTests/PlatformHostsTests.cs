using Microsoft.Extensions.Options;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Configuration;

namespace Orak.UnitTests;

[Trait("Feature", "F-DOM-02")]
public sealed class PlatformHostsTests
{
    private static PlatformHosts Hosts(string domain = "orak.localhost", string cms = "cms.orak.localhost") =>
        new(Options.Create(new PlatformOptions { PlatformDomain = domain, CmsHost = cms }));

    [Theory]
    [InlineData("sweet.orak.localhost")]
    [InlineData("cms2.orak.localhost")]
    [InlineData("shop.example.ir")]
    [InlineData("cms.example.ir")]
    [InlineData("www.example.ir")]
    [InlineData("notorak.localhost")]
    [InlineData("orak.localhost.example.ir")]
    public void CanLeadToTenant_TenantAddress_IsTrue(string host) => Hosts().CanLeadToTenant(host).ShouldBeTrue();

    [Theory]
    [InlineData("orak.localhost")]
    [InlineData("cms.orak.localhost")]
    [InlineData("www.sweet.orak.localhost")]
    [InlineData("xn--mgbu0e1kob.orak.localhost")]
    public void CanLeadToTenant_PlatformAddress_IsFalse(string host) => Hosts().CanLeadToTenant(host).ShouldBeFalse();

    [Theory]
    [MemberData(nameof(TenantSlugTests.ReservedWords), MemberType = typeof(TenantSlugTests))]
    public void CanLeadToTenant_ReservedLabel_IsFalse(string label) =>
        Hosts().CanLeadToTenant($"{label}.orak.localhost").ShouldBeFalse();

    [Fact]
    public void CanLeadToTenant_CmsHostOutsideTheReservedLabels_IsFalse()
    {
        var hosts = Hosts("Orak.Example", "Panel.Orak.Example");

        hosts.CanLeadToTenant("panel.orak.example").ShouldBeFalse();
        hosts.CanLeadToTenant("sweet.orak.example").ShouldBeTrue();
    }
}
