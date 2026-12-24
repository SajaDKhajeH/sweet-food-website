namespace Orak.Modules.Studio.Domain;

/// <summary>How far a request is on its way to a contract (STUDIO.md §4). Stored: append only.</summary>
public enum StudioRequestStatus : byte
{
    New = 1,
    InProgress = 2,

    /// <summary>The customer has a link to films.</summary>
    SamplesSent = 3,

    /// <summary>It ended with a contract.</summary>
    Won = 4,

    /// <summary>It ended without one.</summary>
    Lost = 5,
    Spam = 6,
}
