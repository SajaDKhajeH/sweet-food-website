using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Domain;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// The session of one Blazor circuit (SECURITY.md §2, MULTITENANCY.md §5). No request passes through the cookie's
/// checks while a circuit runs, so they are repeated here. One per circuit scope; once over, it stays over.
/// </summary>
public sealed class CircuitSession(
    IServiceScopeFactory scopes,
    CircuitUser circuitUser,
    ITenantContextAccessor tenantContext,
    TimeProvider timeProvider,
    ILogger<CircuitSession> logger)
{
    private static readonly ClaimsPrincipal Nobody = new(new ClaimsIdentity());

    private ClaimsPrincipal? _opened;
    private DateTimeOffset _checkedAt;
    private bool _over;

    /// <summary>Establishes the user and the tenant in this scope.</summary>
    /// <returns>False when there is no session to establish them from.</returns>
    public Task<bool> StartAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        _opened = principal;

        // Until the check has passed, nobody: not the user of whatever request happens to be at hand.
        circuitUser.Principal = Nobody;
        return CheckAsync(principal, ct);
    }

    /// <summary>Checks now, as on every new connection of the circuit.</summary>
    /// <param name="current">The circuit's principal as it is now.</param>
    public Task<bool> VerifyAsync(ClaimsPrincipal current, CancellationToken ct) =>
        IsSameUser(current) ? CheckAsync(current, ct) : Task.FromResult(End("user_changed"));

    /// <summary>Checks once the last check is old enough; cheap otherwise.</summary>
    /// <param name="current">The circuit's principal as it is now.</param>
    public Task<bool> EnsureValidAsync(ClaimsPrincipal current, CancellationToken ct)
    {
        // The activity that opens the circuit arrives before there is a session to check.
        if (_opened is null)
        {
            return Task.FromResult(true);
        }

        // A reconnect brings the cookie the browser holds then, which may be another user's.
        if (!IsSameUser(current))
        {
            return Task.FromResult(End("user_changed"));
        }

        var now = timeProvider.GetUtcNow();
        if (!_over && !IsExpired(current, now) && now - _checkedAt < IdentityModuleRegistration.SessionCheckInterval)
        {
            return Task.FromResult(true);
        }

        return CheckAsync(current, ct);
    }

    private async Task<bool> CheckAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        if (_over)
        {
            return false;
        }

        var now = timeProvider.GetUtcNow();
        if (IsExpired(principal, now))
        {
            return End("expired");
        }

        // A new scope: the circuit's own context would answer from the entities it already tracks.
        await using var scope = scopes.CreateAsyncScope();
        var signInManager = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        if (await signInManager.ValidateSecurityStampAsync(principal) is null)
        {
            // Logged where it was decided.
            _over = true;
            circuitUser.Principal = Nobody;
            return false;
        }

        TenantInfo? tenant = null;
        if (principal.FindFirstValue(OrakClaimTypes.TenantId) is { } claim)
        {
            tenant = Guid.TryParse(claim, out var tenantId)
                ? await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().FindAsync(tenantId, ct)
                : null;
            if (tenant is null)
            {
                return End("tenant_missing");
            }
        }

        // Another activity may have ended the session while this one was waiting.
        if (_over)
        {
            return false;
        }

        if (tenant is not null)
        {
            tenantContext.Set(tenant);
        }

        circuitUser.Principal = principal;
        _checkedAt = now;
        return true;
    }

    private bool IsSameUser(ClaimsPrincipal current) =>
        _opened is not null
        && Same(current, ClaimTypes.NameIdentifier)
        && Same(current, OrakClaimTypes.TenantId);

    private bool Same(ClaimsPrincipal current, string claimType) =>
        string.Equals(current.FindFirstValue(claimType), _opened?.FindFirstValue(claimType), StringComparison.Ordinal);

    // The cookie's absolute limit, which its own check copies into the principal. Without it the session is refused,
    // as a cookie without a sign-in instant is.
    private static bool IsExpired(ClaimsPrincipal principal, DateTimeOffset now) =>
        !DateTimeOffset.TryParseExact(
            principal.FindFirstValue(SessionCookie.SignedInAtKey),
            "O",
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var signedInAt)
        || now - signedInAt >= SessionCookie.AbsoluteLifetime;

    private bool End(string reason)
    {
        if (!_over)
        {
            logger.LogWarning(
                "Circuit session ended for user {UserId}: {Reason}",
                _opened?.FindFirstValue(ClaimTypes.NameIdentifier),
                reason);
        }

        _over = true;
        circuitUser.Principal = Nobody;
        return false;
    }
}
