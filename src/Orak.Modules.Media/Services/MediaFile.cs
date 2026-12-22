namespace Orak.Modules.Media.Services;

/// <param name="Id">Of this very file, whose content never changes.</param>
/// <param name="ContentType">One of the image types an upload may have.</param>
/// <param name="Content">The file, for the caller to dispose.</param>
public sealed record MediaFile(Guid Id, string ContentType, Stream Content);
