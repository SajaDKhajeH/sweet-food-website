using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

/// <summary>What the server decides about the sites of studios (STUDIO.md §7).</summary>
public sealed class StudioOptions
{
    public const string Section = "Studio";

    /// <summary>The largest film that can be uploaded.</summary>
    [Range(1, 4096)]
    public int MaxFilmMegabytes { get; set; } = 500;

    /// <summary>All films of one studio together.</summary>
    [Range(1, 4096)]
    public int MaxFilmStorageGigabytes { get; set; } = 20;

    /// <summary>Video services whose player may be shown, with everything below their names.</summary>
    public IList<string> EmbedHosts { get; } = [];

    /// <summary>Where the automation system takes requests, such as <c>https://api.example.ir/</c>; none switches that off.</summary>
    public string? AutomationAddress { get; set; }

    /// <summary>Negavid, unless the server names others.</summary>
    public IEnumerable<string> AllowedEmbedHosts => EmbedHosts.Count > 0 ? EmbedHosts : ["negavid.com"];
}
