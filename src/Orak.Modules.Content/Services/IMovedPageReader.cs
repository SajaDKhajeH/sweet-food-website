namespace Orak.Modules.Content.Services;

/// <summary>Knows where pages went whose address was changed. Paths are decoded.</summary>
public interface IMovedPageReader
{
    /// <summary>To be asked only when nothing is found at the path: a page always wins over a redirect.</summary>
    /// <returns>Where the page went, or null.</returns>
    Task<string?> FindAsync(string path, CancellationToken ct);
}
