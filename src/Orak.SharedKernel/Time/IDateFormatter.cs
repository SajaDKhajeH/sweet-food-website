namespace Orak.SharedKernel.Time;

/// <summary>The only place that turns stored (UTC) dates into Jalali Tehran text.</summary>
public interface IDateFormatter
{
    /// <summary>For example "14 Azar 1405", in Persian.</summary>
    string FormatDate(DateTimeOffset instant);

    string FormatDate(DateOnly date);

    /// <summary>Date followed by the Tehran wall-clock time.</summary>
    string FormatDateTime(DateTimeOffset instant);
}
