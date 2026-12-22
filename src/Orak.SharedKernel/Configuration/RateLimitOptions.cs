using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

/// <summary>Defaults are those of SECURITY.md §6.</summary>
public sealed class RateLimitOptions
{
    public const string Section = "RateLimits";

    [Range(1, int.MaxValue)]
    public int FormsPerMinutePerIp { get; set; } = 5;

    [Range(1, int.MaxValue)]
    public int FormsPerHourPerTenant { get; set; } = 100;

    [Range(1, int.MaxValue)]
    public int CheckoutPerMinutePerIp { get; set; } = 5;

    [Range(1, int.MaxValue)]
    public int LoginPerMinutePerIp { get; set; } = 10;

    [Range(1, int.MaxValue)]
    public int OtpPerQuarterHourPerMobile { get; set; } = 3;

    [Range(1, int.MaxValue)]
    public int OtpPerHourPerIp { get; set; } = 10;

    [Range(1, int.MaxValue)]
    public int MediaPerMinutePerIp { get; set; } = 600;

    [Range(1, int.MaxValue)]
    public int UploadsPerMinutePerUser { get; set; } = 30;

    [Range(1, int.MaxValue)]
    public int DefaultPerMinutePerIp { get; set; } = 300;
}
