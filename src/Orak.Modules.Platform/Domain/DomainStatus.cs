namespace Orak.Modules.Platform.Domain;

/// <summary>Numeric values are stored in the database: append only, never reorder.</summary>
public enum DomainStatus : byte
{
    PendingVerification = 1,
    Verified = 2,
    ProvisioningCertificate = 3,
    Active = 4,
    Failed = 5,
    Disabled = 6,
}
