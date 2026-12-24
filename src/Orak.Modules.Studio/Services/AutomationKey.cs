using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Orak.Modules.Studio.Services;

/// <summary>
/// Encrypts what the automation system knows a studio by. The key depends on the tenant, so a value copied to another
/// one cannot be read there.
/// </summary>
internal static class AutomationKey
{
    private const string Purpose = "Orak.Studio.AutomationKey";

    public static string Protect(IDataProtectionProvider provider, Guid tenantId, string key) => For(provider, tenantId).Protect(key);

    /// <returns>Null when it cannot be read any more.</returns>
    public static string? Read(IDataProtectionProvider provider, Guid tenantId, string? encrypted)
    {
        try
        {
            return encrypted is null ? null : For(provider, tenantId).Unprotect(encrypted);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static IDataProtector For(IDataProtectionProvider provider, Guid tenantId) =>
        provider.CreateProtector(Purpose, tenantId.ToString("N"));
}
