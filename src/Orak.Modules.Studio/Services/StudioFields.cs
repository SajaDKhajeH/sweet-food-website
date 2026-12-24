using System.Text;
using Orak.Modules.Content.Services;
using Orak.Modules.Studio.Domain;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Studio.Services;

/// <summary>Reads the fields of a form and remembers the first problem of each.</summary>
internal sealed class StudioFields
{
    private readonly List<(string Field, Error Problem)> _problems = [];

    /// <summary>The first problem with its <see cref="StudioErrors.Field"/>, and the others in the order of the form.</summary>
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
            Fail(StudioErrors.TextTooLong, field);
        }

        return IsVisible(text) ? text : null;
    }

    public string Required(string? value, int maxLength, string field)
    {
        if (Text(value, maxLength, field) is { } text)
        {
            return text;
        }

        Fail(StudioErrors.Required, field);
        return string.Empty;
    }

    /// <param name="value">Empty means: made from the title.</param>
    /// <param name="title">The normalized title.</param>
    /// <param name="field">The property the value came from.</param>
    public string Slug(string? value, string title, string field)
    {
        var isMade = string.IsNullOrWhiteSpace(value);
        var slug = SharedKernel.Text.Slug.Normalize(isMade ? title : value);

        // Without a title there is nothing to make it from, and the title is what has to be corrected.
        if (slug.Length == 0 && !(isMade && title.Length == 0))
        {
            Fail(StudioErrors.SlugInvalid, field);
        }

        return slug;
    }

    /// <returns>Sanitized.</returns>
    public string? Html(string? value, string field)
    {
        if (value?.Length > RichText.MaxLength)
        {
            Fail(StudioErrors.TextTooLong, field);
            return null;
        }

        return RichText.Sanitize(value);
    }

    public void Choice<TEnum>(TEnum value, string field)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            Fail(StudioErrors.ChoiceInvalid, field);
        }
    }

    public string Mobile(string? value, string field)
    {
        if (value?.Length <= StudioText.ShortMaxLength && MobileNumber.TryNormalize(value, out var mobile))
        {
            return mobile;
        }

        Fail(StudioErrors.MobileInvalid, field);
        return string.Empty;
    }

    /// <summary>Joiners and direction marks survive trimming but display as nothing.</summary>
    private static bool IsVisible(string text) => text.EnumerateRunes().Any(r => !Rune.IsWhiteSpace(r) && !Rune.IsControl(r)
        && Rune.GetUnicodeCategory(r) != System.Globalization.UnicodeCategory.Format);
}
