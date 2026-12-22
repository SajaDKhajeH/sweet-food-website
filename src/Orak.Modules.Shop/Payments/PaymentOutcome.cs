namespace Orak.Modules.Shop.Payments;

public enum PaymentOutcome
{
    Succeeded,

    /// <summary>The gateway says so. The buyer may still be paying.</summary>
    NotPaid,

    /// <summary>No clear answer; never taken for one of the others.</summary>
    Unknown,
}
