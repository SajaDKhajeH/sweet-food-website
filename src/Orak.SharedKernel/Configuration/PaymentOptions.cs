using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

public sealed class PaymentOptions
{
    public const string Section = "Payments";

    /// <summary>Shops cannot take orders on their site.</summary>
    public const string NoProvider = "None";

    /// <summary>A page of ours instead of a bank; never in Production.</summary>
    public const string FakeProvider = "Fake";

    [Required]
    public string Provider { get; set; } = NoProvider;
}
