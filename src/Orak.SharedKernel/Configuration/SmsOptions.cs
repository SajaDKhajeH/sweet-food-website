using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

public sealed class SmsOptions
{
    public const string Section = "Sms";

    public const string FakeProvider = "Fake";

    /// <summary>Kavenegar; needs <see cref="ApiKey"/>.</summary>
    public const string KavenegarProvider = "Kavenegar";

    [Required]
    public string Provider { get; set; } = FakeProvider;

    public string? ApiKey { get; set; }
}
