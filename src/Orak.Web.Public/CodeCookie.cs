using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Orak.Modules.Shop.Discounts;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public;

/// <summary>
/// The discount code of a visitor, kept in the browser beside the cart. Signed, so that nobody tries out codes by writing
/// cookies, which <see cref="CodeAttempts"/> would not count.
/// </summary>
internal sealed class CodeCookie(IDataProtectionProvider protection, ITenantContext tenantContext)
{
    public const string Name = "orak.code";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <returns>Null when there is none, or when it is not ours.</returns>
    public string? Read(HttpRequest request)
    {
        try
        {
            return request.Cookies[Name] is { Length: > 0 } value ? Protector().Unprotect(value) : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Remembers the code of a cart, or forgets it when another one is worth typing.</summary>
    public void Keep(HttpContext context, CartCode? code)
    {
        var before = Read(context.Request);
        var after = code is { CanStillCount: true } ? code.Text : null;
        if (code is not null && before != after)
        {
            Write(context.Response, after);
        }
    }

    /// <param name="response">Of the page.</param>
    /// <param name="code">Null takes it away.</param>
    public void Write(HttpResponse response, string? code)
    {
        var options = new CookieOptions
        {
            HttpOnly = true,
            Secure = response.HttpContext.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
        };
        if (code is null)
        {
            response.Cookies.Delete(Name, options);
            return;
        }

        options.MaxAge = Lifetime;
        response.Cookies.Append(Name, Protector().Protect(code), options);
    }

    private IDataProtector Protector() =>
        protection.CreateProtector("Orak.DiscountCode", tenantContext.TenantId!.Value.ToString("N"));
}
