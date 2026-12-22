using Microsoft.AspNetCore.DataProtection;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Encrypts what a tenant's payment gateway knows it by (ADR-0015). The key depends on the tenant, so a value copied to
/// another one cannot be read there.
/// </summary>
internal static class GatewayCredentials
{
    private const string Purpose = "Orak.Shop.GatewayCredentials";

    public static IDataProtector For(IDataProtectionProvider provider, Guid tenantId) =>
        provider.CreateProtector(Purpose, tenantId.ToString("N"));
}
