namespace Orak.Modules.Shop.Services;

/// <summary>When the reconciliation asks the gateway about a payment (SHOP.md §4): the older it is, the less often.</summary>
internal static class PaymentSchedule
{
    /// <summary>How long after its start a payment that was not made counts as failed.</summary>
    public static readonly TimeSpan PaymentTime = TimeSpan.FromMinutes(30);

    /// <summary>After this a gateway that never gave a clear answer is not waited for any more.</summary>
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromHours(24);

    /// <summary>Until then the buyer is most likely still paying.</summary>
    private static readonly TimeSpan FirstCheck = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan Shortest = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Longest = TimeSpan.FromHours(1);

    public static DateTimeOffset First(DateTimeOffset now) => now + FirstCheck;

    /// <summary>For a payment that may still be made. The end of its time is never slept through.</summary>
    public static DateTimeOffset WhilePending(DateTimeOffset startedAt, DateTimeOffset now)
    {
        var next = now + TimeSpan.FromTicks(Math.Clamp((now - startedAt).Ticks / 5, Shortest.Ticks, Longest.Ticks));
        var end = startedAt + PaymentTime;
        return now < end && next > end ? end : next;
    }

    /// <summary>For a payment that failed: a buyer can still pay it late and not come back. Twice as long each time.</summary>
    /// <returns>Null when it is old enough to be left alone.</returns>
    public static DateTimeOffset? AfterFailure(DateTimeOffset startedAt, DateTimeOffset now)
    {
        var age = now - startedAt;
        return age < GiveUpAfter ? now + (age > PaymentTime ? age : PaymentTime) : null;
    }
}
