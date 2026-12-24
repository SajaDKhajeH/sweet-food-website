namespace Orak.Modules.Studio.Domain;

/// <summary>Whether the automation system of the studio has a request. Stored: append only.</summary>
public enum AutomationState : byte
{
    /// <summary>It was not connected when the request came.</summary>
    NotSent = 1,

    /// <summary>Waits for the next try.</summary>
    Pending = 2,
    Sent = 3,

    /// <summary>Given up; the staff may try again.</summary>
    Failed = 4,
}
