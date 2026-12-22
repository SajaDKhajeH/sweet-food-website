namespace Orak.SharedKernel.Time;

/// <summary>The local time of every tenant (ADR-0007).</summary>
public static class TehranTime
{
    // Resolved by id so that the offset rules come from the OS time-zone database.
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");

    public static DateTime Of(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone).DateTime;

    public static DateOnly DayOf(DateTimeOffset instant) => DateOnly.FromDateTime(Of(instant));
}
