namespace Orak.Modules.Media.Services;

/// <summary>Draws the icon under which a site stands on a phone.</summary>
public interface IAppIconPainter
{
    /// <returns>A PNG of <paramref name="size"/> by <paramref name="size"/> pixels.</returns>
    Task<byte[]> PaintAsync(AppIconLook look, AppIconShape shape, int size, CancellationToken ct);
}
