namespace Orak.SharedKernel.Verticals;

/// <summary>What a vertical can switch on. <see cref="Core"/> is on for every tenant (ADR-0006). Not stored.</summary>
public enum VerticalModule
{
    Core,
    Bakery,
    CookingTeacher,
    Shop,
    Studio,
}
