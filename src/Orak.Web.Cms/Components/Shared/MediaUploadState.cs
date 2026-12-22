namespace Orak.Web.Cms.Components.Shared;

internal enum MediaUploadState
{
    Waiting = 1,
    Sending = 2,

    /// <summary>Until the minute is over in which the user has sent as many files as allowed.</summary>
    Paused = 3,
    Done = 4,
    Failed = 5,
}
