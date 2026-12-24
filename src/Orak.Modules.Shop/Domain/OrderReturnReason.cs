namespace Orak.Modules.Shop.Domain;

/// <summary>Why goods or money go back. Numeric values are stored in the database.</summary>
public enum OrderReturnReason
{
    /// <summary>Less than what was paid for was cut or sent.</summary>
    TooShort = 1,

    Defective = 2,
    WrongItem = 3,
    BuyerChangedMind = 4,
    Other = 5,

    /// <summary>Clothing that does not fit.</summary>
    WrongSize = 6,
}
