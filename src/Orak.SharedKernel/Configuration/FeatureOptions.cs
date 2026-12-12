namespace Orak.SharedKernel.Configuration;

/// <summary>Kill switches only.</summary>
public sealed class FeatureOptions
{
    public const string Section = "Features";

    public IDictionary<string, bool> Switches { get; } = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
}
