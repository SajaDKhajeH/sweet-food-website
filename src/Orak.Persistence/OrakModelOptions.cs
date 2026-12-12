using System.Reflection;

namespace Orak.Persistence;

/// <summary>The module assemblies whose entity configurations make up the model.</summary>
public sealed class OrakModelOptions(IEnumerable<Assembly> assemblies)
{
    public IReadOnlyList<Assembly> Assemblies { get; } = [.. assemblies.Distinct()];

    internal string CacheKey => string.Join('|', Assemblies.Select(a => a.FullName));
}
