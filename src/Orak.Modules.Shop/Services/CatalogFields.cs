using System.Text;
using Orak.Modules.Content.Services;
using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>Reads the fields that catalogue forms share and remembers the first problem of each.</summary>
internal sealed class CatalogFields
{
    public const int NameMaxLength = 200;
    public const int TextMaxLength = 500;

    private readonly List<(string Field, Error Problem)> _problems = [];

    /// <summary>The first problem with its <see cref="ShopErrors.Field"/>, and the others in the order of the form.</summary>
    public Error? Error => _problems is [var (_, first), .. var others] ? first with { Others = [.. others.Select(o => o.Problem)] } : null;

    public void Fail(Error problem, string field)
    {
        if (!_problems.Exists(p => p.Field == field))
        {
            _problems.Add((field, problem.For(field)));
        }
    }

    /// <returns>Normalized; null when nothing remains.</returns>
    public string? Text(string? value, int maxLength, string field)
    {
        var text = PersianText.Normalize(value);
        if (text.Length > maxLength)
        {
            Fail(ShopErrors.TextTooLong, field);
        }

        return text.Length == 0 ? null : text;
    }

    public string Name(string? value, string field)
    {
        var name = Text(value, NameMaxLength, field);
        if (!IsVisible(name))
        {
            Fail(ShopErrors.NameRequired, field);
        }

        return name ?? string.Empty;
    }

    /// <param name="value">Empty means: made from the name.</param>
    /// <param name="name">The normalized name.</param>
    /// <param name="field">The property the value came from.</param>
    public string Slug(string? value, string name, string field)
    {
        var isMade = string.IsNullOrWhiteSpace(value);
        var slug = SharedKernel.Text.Slug.Normalize(isMade ? name : value);

        // Without a name there is nothing to make it from, and the name is what has to be corrected.
        if (slug.Length == 0 && !(isMade && !IsVisible(name)))
        {
            Fail(ShopErrors.SlugInvalid, field);
        }

        return slug;
    }

    /// <returns>Sanitized.</returns>
    public string? Html(string? value, string field)
    {
        if (value?.Length > RichText.MaxLength)
        {
            Fail(ShopErrors.TextTooLong, field);
            return null;
        }

        return RichText.Sanitize(value);
    }

    public void Status(PublishStatus value, string field)
    {
        if (!Enum.IsDefined(value))
        {
            Fail(ShopErrors.StatusInvalid, field);
        }
    }

    /// <summary>Joiners and direction marks survive trimming but display as nothing.</summary>
    public static bool IsVisible(string? text) => text is not null && text.EnumerateRunes().Any(Rune.IsLetterOrDigit);
}
