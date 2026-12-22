namespace Orak.Modules.Media.Services;

/// <param name="Id">The asset id.</param>
/// <param name="Width">Of the original; every size keeps the proportions.</param>
/// <param name="Height">Of the original.</param>
/// <param name="AltText">Empty when nobody described the image.</param>
public sealed record MediaImage(Guid Id, int Width, int Height, string AltText);
