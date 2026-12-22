namespace Orak.Modules.Forms.Domain;

/// <summary>Numeric values are stored in the database.</summary>
internal enum OutboxStatus
{
    Pending = 1,
    Sent = 2,

    /// <summary>Given up after the last attempt.</summary>
    Failed = 3,
}
