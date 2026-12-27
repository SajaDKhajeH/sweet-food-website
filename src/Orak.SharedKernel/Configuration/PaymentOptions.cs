using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

public sealed class PaymentOptions
{
    public const string Section = "Payments";

    /// <summary>Shops cannot take orders on their site.</summary>
    public const string NoProvider = "None";

    /// <summary>A page of ours instead of a bank; never in Production.</summary>
    public const string FakeProvider = "Fake";

    public const string ZarinpalProvider = "Zarinpal";

    [Required]
    public string Provider { get; set; } = NoProvider;

    /// <summary>The test side of the real gateway, where no money moves; never in Production.</summary>
    public bool Sandbox { get; set; }

    /// <summary>
    /// The test side of SnappPay, which tells its address to each merchant; with a slash at the end. Without it a server with
    /// <see cref="Sandbox"/> does not have SnappPay. The other gateways have a fixed one.
    /// </summary>
    public Uri? SnappPaySandboxHost { get; set; }

    /// <summary>No real money is paid here. Without a provider nothing is known, so that does not count.</summary>
    public bool IsTest => Provider == FakeProvider || (Provider == ZarinpalProvider && Sandbox);
}
