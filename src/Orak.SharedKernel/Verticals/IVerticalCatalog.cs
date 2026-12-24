using Orak.SharedKernel.Tenancy;

namespace Orak.SharedKernel.Verticals;

/// <summary>What each <see cref="Vertical"/> enables: a pure function of the vertical, never tenant data (ADR-0006).</summary>
public interface IVerticalCatalog
{
    /// <exception cref="ArgumentOutOfRangeException">The vertical is not in the catalogue.</exception>
    VerticalDefinition Get(Vertical vertical);

    /// <returns>Every vertical that has the module.</returns>
    IReadOnlyList<Vertical> ListWith(VerticalModule module);
}
