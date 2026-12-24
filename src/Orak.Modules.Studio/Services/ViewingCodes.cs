using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Studio.Services;

/// <summary>
/// The codes of viewing links that wait to be entered, and how many were sent (SECURITY.md §2a, §6), in the memory of
/// this process: a restart ends them (ADR-0018).
/// </summary>
public sealed class ViewingCodes(IOptions<RateLimitOptions> limits, TimeProvider clock)
{
    private readonly ConcurrentDictionary<Guid, (OneTimeCode Code, string? Shown)> _codes = [];
    private readonly SendCounter _sends = new(clock);

    /// <summary>Counts one more code, unless the number, the client address or the studio has had enough.</summary>
    internal bool TryCountSend(Guid tenantId, string mobile, string? address)
    {
        var limit = limits.Value;
        return _sends.TryCount(
            new SendBudget($"{tenantId:N} mobile {mobile}", limit.OtpPerQuarterHourPerMobile, TimeSpan.FromMinutes(15)),
            new SendBudget($"{tenantId:N} mobile {mobile}", limit.BuyerCodesPerDayPerMobile, TimeSpan.FromDays(1)),
            new SendBudget($"address {address}", limit.BuyerCodesPerHourPerIp, TimeSpan.FromHours(1)),
            new SendBudget($"{tenantId:N}", limit.BuyerCodesPerHourPerTenant, TimeSpan.FromHours(1)));
    }

    /// <summary>Makes any earlier code of the link worthless.</summary>
    /// <param name="linkId">Of the link.</param>
    /// <param name="isShown">Keeps the digits for the page; otherwise only their hash is kept.</param>
    /// <returns>The digits to send.</returns>
    internal string New(Guid linkId, bool isShown)
    {
        var now = clock.GetUtcNow();
        foreach (var (id, old) in _codes)
        {
            if (old.Code.TimeLeft(now) == TimeSpan.Zero)
            {
                _codes.TryRemove(id, out _);
            }
        }

        var (code, digits) = OneTimeCode.Create(now);
        _codes[linkId] = (code, isShown ? digits : null);
        return digits;
    }

    /// <returns>How long the last code is still good, and its digits if they may be shown.</returns>
    internal (TimeSpan Left, string? Shown) Describe(Guid linkId) =>
        _codes.TryGetValue(linkId, out var code) && code.Code.TimeLeft(clock.GetUtcNow()) is var left && left > TimeSpan.Zero
            ? (left, code.Shown)
            : (TimeSpan.Zero, null);

    /// <summary>Uses up one attempt, whatever the outcome.</summary>
    internal bool TryPass(Guid linkId, string? typed) =>
        _codes.TryGetValue(linkId, out var code) && code.Code.TryPass(typed, clock.GetUtcNow());
}
