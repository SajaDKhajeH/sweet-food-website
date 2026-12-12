using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

/// <summary>Top-level configuration keys (DEPLOYMENT.md §3).</summary>
public sealed class PlatformOptions
{
    [Required]
    public string PlatformDomain { get; set; } = string.Empty;

    [Required]
    public string CmsHost { get; set; } = string.Empty;

    public IList<string> TrustedProxies { get; } = [];

    public IList<string> PlatformPublicIps { get; } = [];
}
