using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// The open password resets and how many codes were asked for (SECURITY.md §2, §6). In the memory of this process, as
/// the other limits: a restart ends the open ones (ADR-0018).
/// </summary>
public sealed class PasswordResetFlows(IOptions<RateLimitOptions> limits, TimeProvider timeProvider)
{
    internal const int CodeLength = 6;
    internal const int MaxAttempts = 5;

    internal static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(2);

    /// <summary>For choosing the password, once the code was right.</summary>
    internal static readonly TimeSpan PasswordLifetime = TimeSpan.FromMinutes(10);

    /// <summary>For asking for another code.</summary>
    internal static readonly TimeSpan FlowLifetime = TimeSpan.FromMinutes(15);

    private static readonly TimeSpan MobileWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan AddressWindow = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<string, PasswordResetFlow> _flows = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Queue<DateTimeOffset>> _sends = new(StringComparer.Ordinal);
    private readonly Lock _sendsLock = new();

    /// <summary>Counts one more code for the number and the client address, unless either has had enough.</summary>
    /// <param name="mobile">Normalized; counted whether or not it has an account.</param>
    /// <param name="address">Stands for the client address; clients without one share a budget.</param>
    internal bool TryCountSend(string mobile, string? address)
    {
        var now = timeProvider.GetUtcNow();
        lock (_sendsLock)
        {
            // No window is longer than this one, so the rest is of no use to anybody.
            foreach (var (key, times) in _sends)
            {
                DropBefore(times, now - AddressWindow);
                if (times.Count == 0)
                {
                    _sends.Remove(key);
                }
            }

            var ofMobile = Sends($"mobile {mobile}");
            var ofAddress = Sends($"address {address}");
            DropBefore(ofMobile, now - MobileWindow);
            if (ofMobile.Count >= limits.Value.OtpPerQuarterHourPerMobile || ofAddress.Count >= limits.Value.OtpPerHourPerIp)
            {
                return false;
            }

            ofMobile.Enqueue(now);
            ofAddress.Enqueue(now);
            return true;
        }
    }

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

    private static void DropBefore(Queue<DateTimeOffset> times, DateTimeOffset start)
    {
        while (times.TryPeek(out var time) && time <= start)
        {
            times.Dequeue();
        }
    }

    private Queue<DateTimeOffset> Sends(string key)
    {
        if (!_sends.TryGetValue(key, out var times))
        {
            _sends[key] = times = new Queue<DateTimeOffset>();
        }

        return times;
    }
}
