namespace Orak.Modules.Studio.Services;

/// <summary>A film in the store.</summary>
/// <param name="DurationSeconds">Null when the file does not say.</param>
public sealed record FilmFile(Guid Id, long Bytes, int? DurationSeconds);
