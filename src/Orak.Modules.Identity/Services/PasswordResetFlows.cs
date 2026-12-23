using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// The open password resets and how many codes were asked for (SECURITY.md §2, §6). In the memory of this process, as
/// the other limits: a restart ends the open ones (ADR-0018).
/// </summary>
public sealed class PasswordResetFlows(IOptions<RateLimitOptions> limits, TimeProvider timeProvider)
{
    /// <summary>For choosing the password, once the code was right.</summary>
    internal static readonly TimeSpan PasswordLifetime = TimeSpan.FromMinutes(10);

    /// <summary>For asking for another code.</summary>
    internal static readonly TimeSpan FlowLifetime = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<string, PasswordResetFlow> _flows = new(StringComparer.Ordinal);
    private readonly SendCounter _sends = new(timeProvider);

    /// <summary>Counts one more code for the number and the client address, unless either has had enough.</summary>
    /// <param name="mobile">Normalized; counted whether or not it has an account.</param>
    /// <param name="address">Stands for the client address; clients without one share a budget.</param>
    internal bool TryCountSend(string mobile, string? address) => _sends.TryCount(
        new SendBudget($"mobile {mobile}", limits.Value.OtpPerQuarterHourPerMobile, TimeSpan.FromMinutes(15)),
        new SendBudget($"mobile {mobile}", limits.Value.OtpPerDayPerMobile, TimeSpan.FromDays(1)),
        new SendBudget($"address {address}", limits.Value.OtpPerHourPerIp, TimeSpan.FromHours(1)));

    /// <returns>A new flow and the code to send for it.</returns>
    internal (PasswordResetFlow Flow, string Code) Open(string mobile)
    {
        var now = timeProvider.GetUtcNow();
        foreach (var (id, old) in _flows)
        {
            if (old.EndsAt <= now)
            {
                _flows.TryRemove(id, out _);
            }
        }

        // The id is what lets the holder of a right code set the password, so it is as hard to guess as a key.
        var flow = new PasswordResetFlow(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), mobile);
        var code = flow.NewCode(now);
        _flows[flow.Id] = flow;
        return (flow, code);
    }

    internal PasswordResetFlow? Find(string? id) =>
        id is not null && _flows.TryGetValue(id, out var flow) && flow.EndsAt > timeProvider.GetUtcNow() ? flow : null;

    internal void Close(PasswordResetFlow flow) => _flows.TryRemove(flow.Id, out _);
}
