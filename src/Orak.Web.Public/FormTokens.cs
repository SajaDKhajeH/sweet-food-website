using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public;

/// <summary>
/// Signs the forms of the public site (SECURITY.md §4): a token is good for one kind of form of one tenant and a short
/// time, and its id tells whether the same form arrives twice.
/// </summary>
internal sealed class FormTokens(IDataProtectionProvider protection, ITenantContext tenantContext, TimeProvider clock)
{
    public const string Checkout = "checkout";

    public const string StudioRequest = "studio-request";

    public const string StockAlert = "stock-alert";

    public const string Review = "review";

    private const string Purpose = "Orak.FormToken";

    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(2);

    public string Create(string form) => Protector(form).Protect(string.Create(
        CultureInfo.InvariantCulture, $"{Guid.CreateVersion7():N} {clock.GetUtcNow().ToUnixTimeSeconds()}"));

    /// <returns>The id of the form, or null when the token is not ours, for something else or too old.</returns>
    public Guid? Read(string form, string? token)
    {
        try
        {
            var parts = Protector(form).Unprotect(token ?? string.Empty).Split(' ');
            var issued = DateTimeOffset.FromUnixTimeSeconds(long.Parse(parts[1], CultureInfo.InvariantCulture));
            return clock.GetUtcNow() - issued <= Lifetime ? Guid.ParseExact(parts[0], "N") : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private IDataProtector Protector(string form) =>
        protection.CreateProtector(Purpose, form, tenantContext.TenantId!.Value.ToString("N"));
}
