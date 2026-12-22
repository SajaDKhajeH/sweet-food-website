using Orak.Modules.Media.Domain;

namespace Orak.Modules.Media.Imaging;

internal sealed record ImageFile(string Variant, MediaFormat Format, int Width, int Height, byte[] Content);
