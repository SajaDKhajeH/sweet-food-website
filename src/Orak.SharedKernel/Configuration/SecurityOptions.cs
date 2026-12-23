using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

public sealed class SecurityOptions
{
    public const string Section = "Security";

    /// <summary>Secret. Never committed; generated per run in Development when absent.</summary>
    [Required]
    [MinLength(16)]
    public string IpHashSalt { get; set; } = string.Empty;

    /// <summary>
    /// Where a SuperAdmin may work from: IP addresses or CIDR ranges. Empty allows every address. Read by the CMS only.
    /// </summary>
    public IList<string> SuperAdminAddresses { get; } = [];

    /// <summary>Leads plain HTTP to HTTPS. Only where the app itself sees HTTPS: on IIS, or behind a trusted proxy.</summary>
    public bool RequireHttps { get; set; }
}
