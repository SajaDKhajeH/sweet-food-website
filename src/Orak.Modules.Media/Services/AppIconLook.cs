namespace Orak.Modules.Media.Services;

/// <summary>What the icon of a site on a phone shows: its logo, or a letter in white on its colour.</summary>
/// <param name="Color"><c>#rrggbb</c>.</param>
/// <param name="Letter">Stands in for a missing logo. Without one, or for a script the letters do not have, the colour stays alone.</param>
public sealed record AppIconLook(string Color, string? Letter, Guid? LogoId);
