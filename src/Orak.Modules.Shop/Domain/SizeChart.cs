using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>The measures of the sizes of some garments; products refer to it.</summary>
internal sealed class SizeChart : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    /// <summary>For the staff and above the chart on the site; unique within the tenant.</summary>
    public string Name { get; private set; } = string.Empty;

    public SizeChartKind Kind { get; private set; }

    /// <summary>What a buyer should know as well, such as "between two sizes, take the larger one".</summary>
    public string? Note { get; private set; }

    /// <summary>A list of <see cref="Services.SizeChartRow"/>.</summary>
    public string RowsJson { get; private set; } = "[]";

    public byte[] RowVersion { get; private set; } = [];

    internal void Apply(string name, SizeChartKind kind, string? note, string rowsJson)
    {
        Name = name;
        Kind = kind;
        Note = note;
        RowsJson = rowsJson;
    }
}
