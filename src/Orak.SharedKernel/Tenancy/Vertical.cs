namespace Orak.SharedKernel.Tenancy;

/// <summary>Numeric values are stored in the database: append only, never reorder.</summary>
public enum Vertical : byte
{
    Bakery = 1,
    CookingTeacher = 2,

    /// <summary>A shop that sells fabric; every shop before 2026-12-24 is one (ADR-0024).</summary>
    FabricShop = 3,

    /// <summary>A photography and film studio.</summary>
    Studio = 4,

    /// <summary>A shop that sells anything else, by the piece.</summary>
    GeneralShop = 5,

    /// <summary>A shop that sells clothing, by colour and size (ADR-0025).</summary>
    ClothingShop = 6,
}
