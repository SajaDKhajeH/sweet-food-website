namespace Orak.SharedKernel.Tenancy;

/// <summary>Numeric values are stored in the database: append only, never reorder.</summary>
public enum Vertical : byte
{
    Bakery = 1,
    CookingTeacher = 2,
    Shop = 3,

    /// <summary>A photography and film studio.</summary>
    Studio = 4,
}
