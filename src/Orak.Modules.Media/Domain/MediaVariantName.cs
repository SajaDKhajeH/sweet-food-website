namespace Orak.Modules.Media.Domain;

/// <summary>The sizes every image has. A smaller image has them all too, but is never enlarged.</summary>
internal static class MediaVariantName
{
    public const string Thumb = "thumb";
    public const string Medium = "md";
    public const string Large = "lg";
    public const string Original = "original";

    /// <summary>Resized ones with their greatest width, largest first.</summary>
    public static readonly IReadOnlyList<(string Name, int MaxWidth)> Resized = [(Large, 1600), (Medium, 800), (Thumb, 320)];
}
