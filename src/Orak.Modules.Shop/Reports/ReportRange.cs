using Orak.SharedKernel.Time;

namespace Orak.Modules.Shop.Reports;

/// <summary>The days of a report, both included.</summary>
public sealed record ReportRange
{
    /// <summary>A report reads every sale of its days, so there is an end to them.</summary>
    public const int MaxDays = 366;

    private ReportRange(ReportPeriod period, DateOnly from, DateOnly to) => (Period, From, To) = (period, from, to);

    public ReportPeriod Period { get; }

    public DateOnly From { get; }

    public DateOnly To { get; }

    public int Days => To.DayNumber - From.DayNumber + 1;

    internal DateTimeOffset Start => TehranTime.StartOf(From);

    /// <summary>The first moment after it.</summary>
    internal DateTimeOffset End => TehranTime.StartOf(To.AddDays(1));

    /// <param name="period">Which days.</param>
    /// <param name="today">In Tehran.</param>
    /// <param name="from">Only for <see cref="ReportPeriod.Custom"/>.</param>
    /// <param name="to">Only for <see cref="ReportPeriod.Custom"/>.</param>
    /// <returns>This month for a period that does not exist or that cannot be reported.</returns>
    public static ReportRange Of(ReportPeriod period, DateOnly today, DateOnly? from = null, DateOnly? to = null)
    {
        var month = JalaliDate.StartOfMonth(today);
        return period switch
        {
            ReportPeriod.Today => new(period, today, today),
            ReportPeriod.Week => new(period, today.AddDays(-6), today),
            ReportPeriod.LastMonth => new(period, JalaliDate.AddMonths(month, -1), month.AddDays(-1)),
            ReportPeriod.Custom when from is { } first && to is { } last && IsPossible(first, last) => new(period, first, last),
            _ => new(ReportPeriod.ThisMonth, month, today),
        };
    }

    public static bool IsPossible(DateOnly from, DateOnly to) =>
        to >= from && to.DayNumber - from.DayNumber < MaxDays;

    /// <returns>What to compare it with: as many days of the month before, or as many days before.</returns>
    public ReportRange Before()
    {
        switch (Period)
        {
            case ReportPeriod.ThisMonth:
                // The month before can be a day shorter.
                var last = From.AddDays(-1);
                var same = JalaliDate.AddMonths(From, -1).AddDays(Days - 1);
                return new(ReportPeriod.Custom, JalaliDate.AddMonths(From, -1), same < last ? same : last);
            case ReportPeriod.LastMonth:
                return new(ReportPeriod.Custom, JalaliDate.AddMonths(From, -1), From.AddDays(-1));
            default:
                return new(ReportPeriod.Custom, From.AddDays(-Days), From.AddDays(-1));
        }
    }
}
