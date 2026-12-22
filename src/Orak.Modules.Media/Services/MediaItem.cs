namespace Orak.Modules.Media.Services;

/// <summary>An image as the library lists it.</summary>
/// <param name="Id">The asset id.</param>
/// <param name="FileName">As the user named the file.</param>
/// <param name="AltText">Empty when nobody described the image.</param>
/// <param name="Width">Of the original.</param>
/// <param name="Height">Of the original.</param>
/// <param name="SizeBytes">All stored sizes together.</param>
/// <param name="CreatedAt">When it was uploaded.</param>
/// <param name="IsUsed">Whether anything shows it.</param>
public sealed record MediaItem(
    Guid Id,
    string FileName,
    string AltText,
    int Width,
    int Height,
    long SizeBytes,
    DateTimeOffset CreatedAt,
    bool IsUsed);
