namespace Orak.SharedKernel.Verticals;

/// <summary>What a vertical can switch on. <see cref="Core"/> is on for every tenant (ADR-0006). Not stored.</summary>
public enum VerticalModule
{
    Core,
    Bakery,
    CookingTeacher,
    Shop,

    /// <summary>What only a shop for fabric needs: sale by the metre, the width of a fabric, the guide of lengths.</summary>
    Fabric,
    Studio,
}
