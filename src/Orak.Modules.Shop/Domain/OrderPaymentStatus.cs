namespace Orak.Modules.Shop.Domain;

public enum OrderPaymentStatus
{
    /// <summary>The buyer was sent to the gateway; nothing is known yet.</summary>
    Pending = 1,

    Succeeded = 2,

    /// <summary>Not made in time. One that turns out to be paid after all still becomes <see cref="Succeeded"/>.</summary>
    Failed = 3,
}
