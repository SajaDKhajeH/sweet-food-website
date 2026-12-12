namespace Orak.Modules.Platform.Domain;

/// <summary>Numeric values are stored in the database: append only, never reorder.</summary>
public enum SubscriptionStatus : byte
{
    Trialing = 1,
    Active = 2,
    PastDue = 3,
    Expired = 4,
    Cancelled = 5,
}
