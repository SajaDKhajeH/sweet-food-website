namespace Orak.Modules.Shop.Domain;

/// <summary>What is measured of a person or a garment, in centimetres. Numeric values are stored in the database, also in the texts of <see cref="Services.MeasureValues"/>.</summary>
[Flags]
public enum BodyMeasure
{
    None = 0,
    Height = 1,
    Bust = 2,
    Waist = 4,
    Hip = 8,
    Shoulder = 16,
    Sleeve = 32,

    /// <summary>Of the garment, from the shoulder or the waist down.</summary>
    Length = 64,

    /// <summary>Of a leg, on the inside.</summary>
    Inseam = 128,
}
