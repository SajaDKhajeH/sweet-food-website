using System.Buffers.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// The products a guest has kept, as they are written into a cookie (ADR-0030). The visitor can write anything into it, so
/// it is a wish until the database confirms it.
/// </summary>
public sealed class FavoriteList
{
    /// <summary>Of a guest and of a buyer. So many fit into one cookie.</summary>
    public const int MaxCount = 100;

    private const char Separator = '.';

    /// <summary>Of a <see cref="Guid"/> in Base64.</summary>
    private const int IdLength = 22;

    private readonly List<Guid> _products;

    private FavoriteList(List<Guid> products) => _products = products;

    /// <summary>The one added last comes first.</summary>
    public IReadOnlyList<Guid> Products => _products;

    /// <summary>Whatever cannot be read is left out.</summary>
    public static FavoriteList Parse(string? text)
    {
        var products = new List<Guid>();
        Span<byte> bytes = stackalloc byte[16];
        foreach (var part in (text ?? string.Empty).Split(Separator, MaxCount + 1).Take(MaxCount))
        {
            if (part.Length == IdLength && Base64Url.IsValid(part) && Base64Url.TryDecodeFromChars(part, bytes, out var written)
                && written == bytes.Length && new Guid(bytes) is var product && !products.Contains(product))
            {
                products.Add(product);
            }
        }

        return new FavoriteList(products);
    }

    /// <summary>Has only characters that need no encoding in a cookie.</summary>
    public override string ToString() => string.Join(Separator, _products.Select(p => Base64Url.EncodeToString(p.ToByteArray())));

    /// <summary>One that is there already stays where it is.</summary>
    /// <returns>False when the list is full; nothing has changed then.</returns>
    public bool TryAdd(Guid product)
    {
        if (_products.Contains(product))
        {
            return true;
        }

        if (_products.Count >= MaxCount)
        {
            return false;
        }

        _products.Insert(0, product);
        return true;
    }

    public void Remove(Guid product) => _products.Remove(product);

    /// <summary>Forgets all others.</summary>
    public void KeepOnly(IReadOnlyCollection<Guid> products) => _products.RemoveAll(p => !products.Contains(p));
}
