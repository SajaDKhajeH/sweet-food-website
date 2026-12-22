using Orak.Modules.Media.Domain;

namespace Orak.Modules.Media.Imaging;

/// <param name="Format">Of the upload, and so of the stored original.</param>
/// <param name="Width">As displayed, after the turn the camera asked for.</param>
/// <param name="Height">As displayed, after the turn the camera asked for.</param>
/// <param name="Files">Every file to store.</param>
internal sealed record ProcessedImage(MediaFormat Format, int Width, int Height, IReadOnlyList<ImageFile> Files);
