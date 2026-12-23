using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// The browsers in which somebody has signed in before (SECURITY.md §2). While strangers keep an account locked with wrong
/// passwords, its user can still sign in from such a browser. The cookie is no proof of anything else: it only allows a
/// few attempts, counted for the browser instead of the account.
/// </summary>
internal sealed class KnownDevices(IDataProtectionProvider protection, TimeProvider clock)
{
    public const string CookieName = "__Host-orak.device";

    // Several people may work at one computer.
    private const int MaxUsers = 5;

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(180);

    private readonly IDataProtector _protector = protection.CreateProtector("Orak.KnownDevice");
    private readonly SendCounter _attempts = new(clock);

    /// <summary>Uses up one attempt of the browser with this account.</summary>
    /// <returns>False for an unknown browser, and for one that has tried as often as an account allows.</returns>
    public bool MayTryLocked(HttpContext context, Guid userId) =>
        Read(context) is { } device
        && device.Users.Contains(userId)
        && _attempts.TryCount(new SendBudget(
            $"{device.Id:N} {userId:N}", IdentityModuleRegistration.MaxFailedAccessAttempts, IdentityModuleRegistration.LockoutDuration));

    /// <summary>After a sign-in with the password.</summary>
    public void Remember(HttpContext context, Guid userId)
    {
        var known = Read(context);
        Guid[] users = [userId, .. (known?.Users ?? []).Where(u => u != userId).Take(MaxUsers - 1)];
        var text = string.Join(' ', users.Prepend(known?.Id ?? Guid.NewGuid()).Select(id => id.ToString("N", CultureInfo.InvariantCulture)));

        // The __Host- prefix requires Secure, Path=/ and no Domain.
        context.Response.Cookies.Append(CookieName, _protector.Protect(text), new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            IsEssential = true,
            MaxAge = Lifetime,
        });
    }

    private Device? Read(HttpContext context)
    {
        try
        {
            return context.Request.Cookies[CookieName] is { Length: > 0 } value
                && _protector.Unprotect(value).Split(' ').Select(id => Guid.ParseExact(id, "N")).ToArray() is [var id, .. var users]
                    ? new Device(id, users)
                    : null;
        }
        catch (CryptographicException)
        {
            // Not ours, or from a server whose keys are gone.
            return null;
        }
    }

    private sealed record Device(Guid Id, Guid[] Users);
}
