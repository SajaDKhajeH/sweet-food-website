namespace Orak.Web.Public;

/// <summary>What the page of an unpaid order says first.</summary>
public enum PaymentNotice
{
    None,
    NotPaid,

    /// <summary>The gateway gave no clear answer; the reconciliation asks again.</summary>
    Waiting,

    /// <summary>The buyer could not be sent to the gateway.</summary>
    Unavailable,
}
