namespace Orak.Modules.Shop.Domain;

/// <summary>Where an order came from. Numeric values are stored in the database.</summary>
public enum OrderSource
{
    /// <summary>The buyer made it on the site.</summary>
    Site = 1,

    /// <summary>The staff wrote it down for a buyer who called or sent a message.</summary>
    Phone = 2,

    /// <summary>Sold over the counter; the goods are gone already.</summary>
    InStore = 3,
}
