namespace Orak.Modules.Studio.Domain;

/// <summary>A step in the history of a request. Stored: append only.</summary>
public enum StudioRequestEventKind : byte
{
    /// <summary>The note is the name of the new status.</summary>
    StatusChanged = 1,

    /// <summary>The note is the name of the person; without one nobody has it any more.</summary>
    Assigned = 2,

    /// <summary>The note is the day in the Jalali calendar; without one there is none any more.</summary>
    FollowUpSet = 3,
    Note = 4,
    LinkCreated = 5,
    LinkExtended = 6,
    LinkRevoked = 7,

    /// <summary>The customer opened the films for the first time.</summary>
    LinkOpened = 8,
    ContactCorrected = 9,
}
