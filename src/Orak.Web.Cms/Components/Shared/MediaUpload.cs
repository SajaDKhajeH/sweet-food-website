using Microsoft.AspNetCore.Components.Forms;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>One file on its way into the media library.</summary>
internal sealed class MediaUpload(IBrowserFile file)
{
    public IBrowserFile File { get; } = file;

    public MediaUploadState State { get; set; } = MediaUploadState.Waiting;

    /// <summary>Of the file, from 0 to 100. The sizes are made after it has arrived.</summary>
    public int Percent { get; set; }

    /// <summary>Why it failed.</summary>
    public string? Error { get; set; }
}
