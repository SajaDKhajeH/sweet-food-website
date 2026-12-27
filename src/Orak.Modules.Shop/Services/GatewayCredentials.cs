using Microsoft.AspNetCore.DataProtection;
using Orak.Modules.Shop.Payments;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Encrypts what a tenant's payment gateway knows it by (ADR-0015). The key depends on the tenant, so a value copied to
/// another one cannot be read there; nor can the codes of one gateway be sent to another one.
/// </summary>
internal static class GatewayCredentials
{
    private const string Purpose = "Orak.Shop.GatewayCredentials";

    public static IDataProtector For(
        IDataProtectionProvider provider, Guid tenantId, OnlinePaymentMethod method = OnlinePaymentMethod.Card) =>
        method == OnlinePaymentMethod.Card
            ? provider.CreateProtector(Purpose, tenantId.ToString("N"))
            : provider.CreateProtector(Purpose, tenantId.ToString("N"), method.ToString());
}
