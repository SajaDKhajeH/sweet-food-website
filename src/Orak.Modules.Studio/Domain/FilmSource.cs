namespace Orak.Modules.Studio.Domain;

/// <summary>Where a film is played from. Stored: append only.</summary>
public enum FilmSource : byte
{
    /// <summary>A file on our own server.</summary>
    File = 1,

    /// <summary>The player of a video service, such as Negavid, in a frame.</summary>
    Embed = 2,
}
