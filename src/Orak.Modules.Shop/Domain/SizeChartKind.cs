namespace Orak.Modules.Shop.Domain;

/// <summary>What the numbers of a chart were measured on. Numeric values are stored in the database.</summary>
public enum SizeChartKind
{
    /// <summary>The largest body that a size still fits; only such a chart can say which size somebody needs.</summary>
    Body = 1,

    /// <summary>The garment itself, laid flat.</summary>
    Garment = 2,
}
