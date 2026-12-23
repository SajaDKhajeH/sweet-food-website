using Orak.SharedKernel.Security;

namespace Orak.Modules.Shop.Services;

/// <summary>One sign-in between the number and the code, in memory only. Everything is read and written under its lock.</summary>
/// <param name="id">The secret in the cookie of the browser that asked for the code.</param>
/// <param name="tenantId">The shop whose code it is; it opens no account of another one.</param>
/// <param name="mobile">Canonical.</param>
internal sealed class BuyerLoginFlow(string id, Guid tenantId, string mobile)
{
    private readonly Lock _lock = new();

    private OneTimeCode? _code;
    private string? _shownCode;

    public string Id => id;

    public Guid TenantId => tenantId;

    public string Mobile => mobile;

    /// <summary>After this the flow is forgotten.</summary>
    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>Whether the code in force stood on the page.</summary>
    public bool IsCodeShown
    {
        get
        {
            lock (_lock)
            {
                return _shownCode is not null;
            }
        }
    }

    /// <summary>Makes any earlier code of the flow worthless.</summary>
    /// <param name="now">The time.</param>
    /// <param name="isShown">Keeps the digits for the page; otherwise only their hash is kept.</param>
    /// <returns>The digits to send.</returns>
    public string NewCode(DateTimeOffset now, bool isShown)
    {
        var (code, digits) = OneTimeCode.Create(now);
        lock (_lock)
        {
            _code = code;
            _shownCode = isShown ? digits : null;
            EndsAt = now + BuyerLoginFlows.FlowLifetime;
        }

        return digits;
    }

    public BuyerLoginState Describe(DateTimeOffset now)
    {
        lock (_lock)
        {
            var left = _code?.TimeLeft(now) ?? TimeSpan.Zero;
            return new BuyerLoginState(mobile, left, left > TimeSpan.Zero ? _shownCode : null);
        }
    }

    /// <summary>Uses up one attempt, whatever the outcome.</summary>
    public bool TryPass(string? typed, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_code?.TryPass(typed, now) != true)
            {
                return false;
            }

            // Only for the same form sent twice.
            var end = now + BuyerLoginFlows.LifetimeAfterPassing;
            EndsAt = end < EndsAt ? end : EndsAt;
            return true;
        }
    }
}
