namespace Orak.Modules.Shop.Domain;

public enum ReviewStatus
{
    /// <summary>Waits for the staff; also after the buyer changed one that was published.</summary>
    Pending = 1,

    /// <summary>Visitors see it.</summary>
    Approved = 2,

    Rejected = 3,
}
