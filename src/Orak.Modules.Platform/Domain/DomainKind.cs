namespace Orak.Modules.Platform.Domain;

/// <summary>Numeric values are stored in the database: append only, never reorder.</summary>
public enum DomainKind : byte
{
    PlatformSubdomain = 1,
    Custom = 2,
}
