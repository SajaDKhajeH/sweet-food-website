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

    /// <summary>Many buyers share the address of their mobile carrier.</summary>
    [Range(1, int.MaxValue)]
    public int CheckoutPerMinutePerIp { get; set; } = 20;

    /// <summary>Orders of a shop that hold stock and wait for the payment, with one mobile number.</summary>
    [Range(1, int.MaxValue)]
    public int UnpaidOrdersPerMobile { get; set; } = 3;

    /// <summary>The same from one address; many buyers share that of their mobile carrier.</summary>
    [Range(1, int.MaxValue)]
    public int UnpaidOrdersPerIp { get; set; } = 10;

    /// <summary>Discount codes that somebody types; many buyers share the address of their mobile carrier.</summary>
    [Range(1, int.MaxValue)]
    public int CodePerMinutePerIp { get; set; } = 20;

    [Range(1, int.MaxValue)]
    public int LoginPerMinutePerIp { get; set; } = 10;

    [Range(1, int.MaxValue)]
    public int OtpPerQuarterHourPerMobile { get; set; } = 3;

    /// <summary>Codes for a new password of a user of the CMS.</summary>
    [Range(1, int.MaxValue)]
    public int OtpPerDayPerMobile { get; set; } = 10;

    [Range(1, int.MaxValue)]
    public int OtpPerHourPerIp { get; set; } = 10;

    /// <summary>Codes for the sign-in of a buyer; the limit of a quarter of an hour is that of every code.</summary>
    [Range(1, int.MaxValue)]
    public int BuyerCodesPerDayPerMobile { get; set; } = 10;

    /// <summary>Many buyers share the address of their mobile carrier.</summary>
    [Range(1, int.MaxValue)]
    public int BuyerCodesPerHourPerIp { get; set; } = 60;

    /// <summary>Each code costs the shop a message.</summary>
    [Range(1, int.MaxValue)]
    public int BuyerCodesPerHourPerTenant { get; set; } = 300;

    /// <summary>Forms of the sign-in and the account of a buyer.</summary>
    [Range(1, int.MaxValue)]
    public int AccountPerMinutePerIp { get; set; } = 20;

    [Range(1, int.MaxValue)]
    public int MediaPerMinutePerIp { get; set; } = 600;

    [Range(1, int.MaxValue)]
    public int UploadsPerMinutePerUser { get; set; } = 30;

    [Range(1, int.MaxValue)]
    public int DefaultPerMinutePerIp { get; set; } = 300;
}
