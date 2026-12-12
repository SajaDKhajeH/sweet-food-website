using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Orak.Modules.Identity.Services;

/// <summary>The CMS session cookie (SECURITY.md §2). Name and flags are the same in every environment.</summary>
internal static class SessionCookie
{
    public const string Name = "__Host-orak.auth";

    /// <summary>Authentication property holding the sign-in instant; renewals carry it over unchanged.</summary>
    public const string SignedInAtKey = "orak.signedInAt";

    public static readonly TimeSpan IdleLifetime = TimeSpan.FromHours(8);

    public static readonly TimeSpan AbsoluteLifetime = TimeSpan.FromDays(14);

    public static void Configure(CookieAuthenticationOptions options)
    {
        // The __Host- prefix requires Secure, Path=/ and no Domain.
        options.Cookie.Name = Name;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.Path = "/";

        options.LoginPath = "/account/login";
        options.LogoutPath = "/account/logout";
        options.ExpireTimeSpan = IdleLifetime;
        options.SlidingExpiration = true;

        // A page the user may not see is indistinguishable from a page that does not exist.
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        };
        options.Events.OnValidatePrincipal = ValidateAsync;

        // The login page and the logout endpoint redirect by themselves. Left on, the handler would also copy
        // the decoded ReturnUrl into Location, and Kestrel fails the request on a non-ASCII header value.
        options.Events.OnRedirectToReturnUrl = _ => Task.CompletedTask;
    }

    public static void StampSignIn(AuthenticationProperties properties, DateTimeOffset at) =>
        properties.Items[SignedInAtKey] = at.ToString("O", CultureInfo.InvariantCulture);

    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        // Sliding renewal alone would keep an active session alive for ever.
        context.Properties.Items.TryGetValue(SignedInAtKey, out var value);
        var now = context.Options.TimeProvider!.GetUtcNow();
        if (!DateTimeOffset.TryParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var signedInAt)
            || now - signedInAt >= AbsoluteLifetime)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(context.Scheme.Name);
            return;
        }

        await SecurityStampValidator.ValidatePrincipalAsync(context);
    }
}
