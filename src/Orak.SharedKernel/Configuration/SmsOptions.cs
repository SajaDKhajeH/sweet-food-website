using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

public sealed class SmsOptions
{
    public const string Section = "Sms";

    public const string FakeProvider = "Fake";

    [Required]
    public string Provider { get; set; } = FakeProvider;

    public string? ApiKey { get; set; }

    public string? SenderLine { get; set; }
}
