using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

public sealed class SecurityOptions
{
    public const string Section = "Security";

    /// <summary>Secret. Never committed; generated per run in Development when absent.</summary>
    [Required]
    [MinLength(16)]
    public string IpHashSalt { get; set; } = string.Empty;
}
