using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

/// <summary>Where the public app keeps what it remembers of the tenants (ADR-0022).</summary>
public sealed class CacheOptions
{
    public const string Section = "Cache";

    /// <summary>
    /// How to reach a Redis server, such as <c>localhost:6379,password=…</c>; then it is kept there too, for all servers and
    /// over a restart. Empty: in the memory of the app only.
    /// </summary>
    public string? Redis { get; set; }

    /// <summary>In front of every key, for two sites that share one Redis server.</summary>
    [Required]
    public string KeyPrefix { get; set; } = "orak:";
}
