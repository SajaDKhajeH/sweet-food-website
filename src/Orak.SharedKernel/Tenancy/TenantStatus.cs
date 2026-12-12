namespace Orak.SharedKernel.Tenancy;

/// <summary>Numeric values are stored in the database: append only, never reorder.</summary>
public enum TenantStatus : byte
{
    PendingSetup = 1,
    Active = 2,
    Suspended = 3,
    Archived = 4,
}
