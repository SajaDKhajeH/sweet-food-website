namespace Orak.Modules.Studio.Services;

/// <summary>A part of the work with requests.</summary>
public enum StudioRequestQueue
{
    All,

    /// <summary>Nobody has looked at it yet.</summary>
    New,

    /// <summary>Not ended.</summary>
    Open,

    /// <summary>Not ended, and given to whoever asks.</summary>
    Mine,

    /// <summary>Its day has come.</summary>
    Due,

    /// <summary>Not ended, and nobody takes care of it.</summary>
    Unassigned,
}
