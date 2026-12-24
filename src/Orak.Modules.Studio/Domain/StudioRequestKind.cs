namespace Orak.Modules.Studio.Domain;

/// <summary>What somebody asks the studio for. Stored: append only.</summary>
public enum StudioRequestKind : byte
{
    /// <summary>To be shown films that are not public.</summary>
    Samples = 1,

    /// <summary>To be called about prices, dates and the like.</summary>
    Consultation = 2,
}
