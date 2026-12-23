using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// The open sign-ins of buyers and how many codes were sent (SECURITY.md §2a, §6), in the memory of this process: a
/// restart ends the open ones (ADR-0018).
/// </summary>
public sealed class BuyerLoginFlows(IOptions<RateLimitOptions> limits, TimeProvider clock)
{
    /// <summary>For asking for another code.</summary>
    internal static readonly TimeSpan FlowLifetime = TimeSpan.FromMinutes(15);

    internal static readonly TimeSpan LifetimeAfterPassing = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, BuyerLoginFlow> _flows = new(StringComparer.Ordinal);
    private readonly SendCounter _sends = new(clock);

    /// <summary>
    /// Counts one more code, unless the number, the client address or the shop has had enough. The limit per address is
    /// high because many buyers share one at their mobile carrier; that of the shop bounds what an attack costs it.
    /// </summary>
    internal bool TryCountSend(Guid tenantId, string mobile, string? address)
    {
        var limit = limits.Value;
        return _sends.TryCount(
            new SendBudget($"{tenantId:N} mobile {mobile}", limit.OtpPerQuarterHourPerMobile, TimeSpan.FromMinutes(15)),
            new SendBudget($"{tenantId:N} mobile {mobile}", limit.BuyerCodesPerDayPerMobile, TimeSpan.FromDays(1)),
            new SendBudget($"address {address}", limit.BuyerCodesPerHourPerIp, TimeSpan.FromHours(1)),
            new SendBudget($"{tenantId:N}", limit.BuyerCodesPerHourPerTenant, TimeSpan.FromHours(1)));
    }

    /// <summary>A flow without a code yet.</summary>
    internal BuyerLoginFlow Open(Guid tenantId, string mobile)
    {
        var now = clock.GetUtcNow();
        foreach (var (id, old) in _flows)
        {
            if (old.EndsAt <= now)
            {
                _flows.TryRemove(id, out _);
            }
        }

        return new BuyerLoginFlow(RandomNumberGenerator.GetHexString(64, lowercase: true), tenantId, mobile);
    }

    /// <summary>From now on it can be found.</summary>
    internal void Keep(BuyerLoginFlow flow) => _flows[flow.Id] = flow;

    /// <param name="id">From the cookie, which anybody can write.</param>
    /// <param name="tenantId">The shop of the request: a code of one shop is nothing in another.</param>
    internal BuyerLoginFlow? Find(string? id, Guid tenantId) =>
        id is not null
        && _flows.TryGetValue(id, out var flow)
        && flow.TenantId == tenantId
        && flow.EndsAt > clock.GetUtcNow()
            ? flow
            : null;
}
