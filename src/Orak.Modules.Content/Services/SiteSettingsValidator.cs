using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using Orak.Modules.Content.Domain;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Content.Services;

internal static partial class SiteSettingsValidator
{
    /// <param name="defaultColor">What the site has while nothing is chosen.</param>
    /// <returns>
    /// The values to store, or the first problem with the others. Its details name the <see cref="SiteSettingsService.ErrorField"/>.
    /// </returns>
    public static Result<SiteSettingsValues> Validate(SiteSettingsInput input, string defaultColor = ThemeColor.DefaultPrimary)
    {
        List<(string Field, Error Problem)> problems = [];

        var name = Text(input.BusinessName, SiteSettingsInput.NameMaxLength, nameof(input.BusinessName));

        // Joiners and direction marks survive trimming but display as nothing.
        if (name is null || !name.EnumerateRunes().Any(Rune.IsLetterOrDigit))
        {
            Fail(ContentErrors.BusinessNameRequired, nameof(input.BusinessName));
        }

        var values = new SiteSettingsValues(
            name ?? string.Empty,
            Text(input.Tagline, SiteSettingsInput.NameMaxLength, nameof(input.Tagline)),
            Phone(input.Phone),
            Mobile(input.Mobile, nameof(input.Mobile)),
            Email(input.Email, nameof(input.Email)),
            Text(input.Address, SiteSettingsInput.TextMaxLength, nameof(input.Address)),
            SiteSettingsJson.Write(Links()),
            Text(input.DefaultSeoTitle, SiteSettingsInput.NameMaxLength, nameof(input.DefaultSeoTitle)),
            Text(input.DefaultSeoDescription, SiteSettingsInput.TextMaxLength, nameof(input.DefaultSeoDescription)),
            SiteSettingsJson.Write(Tokens()),
            Email(input.NotificationEmail, nameof(input.NotificationEmail)),
            Mobile(input.NotificationMobile, nameof(input.NotificationMobile)),
            input.LogoMediaId,
            Mobile(input.NotificationMobile2, nameof(input.NotificationMobile2)),
            Mobile(input.NotificationMobile3, nameof(input.NotificationMobile3)));

        return problems is [var (_, first), .. var others]
            ? Result.Failure<SiteSettingsValues>(first with { Others = [.. others.Select(o => o.Problem)] })
            : Result.Success(values);

        void Fail(Error problem, string field)
        {
            if (!problems.Exists(p => p.Field == field))
            {
                problems.Add((field, problem with
                {
                    Details = new Dictionary<string, string> { [SiteSettingsService.ErrorField] = field },
                }));
            }
        }

        string? Text(string? value, int maxLength, string field)
        {
            var text = PersianText.Normalize(value);
            if (text.Length > maxLength)
            {
                Fail(ContentErrors.TextTooLong, field);
            }

            return text.Length == 0 ? null : text;
        }

        string? Phone(string? value)
        {
            var phone = PhoneSeparators().Replace(PersianText.Normalize(value), string.Empty);
            if (phone.Length == 0)
            {
                return null;
            }

            if (phone.StartsWith("+98", StringComparison.Ordinal))
            {
                phone = "0" + phone[3..];
            }

            if (!PhoneDigits().IsMatch(phone))
            {
                Fail(ContentErrors.PhoneInvalid, nameof(input.Phone));
            }

            return phone;
        }

        string? Mobile(string? value, string field)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            if (!MobileNumber.TryNormalize(value, out var mobile))
            {
                Fail(ContentErrors.MobileInvalid, field);
            }

            return mobile;
        }

        string? Email(string? value, string field)
        {
            var email = Text(value, SiteSettingsInput.EmailMaxLength, field);

            // MailAddress also accepts a display name, which is not part of an address.
            if (email is not null
                && (!MailAddress.TryCreate(email, out var parsed) || parsed.Address != email || email.Any(char.IsWhiteSpace)))
            {
                Fail(ContentErrors.EmailInvalid, field);
            }

            return email;
        }

        SortedDictionary<string, string> Links()
        {
            var links = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var network in Enum.GetValues<SocialNetwork>())
            {
                if (!input.SocialLinks.TryGetValue(network, out var text) || string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                if (SocialLinks.Normalize(network, text) is { } url)
                {
                    links.Add(network.ToString(), url);
                    if (input.SocialIcons.GetValueOrDefault(network) is { } icon)
                    {
                        links.Add(SiteSettingsJson.IconKey(network), icon.ToString());
                    }
                }
                else
                {
                    Fail(ContentErrors.SocialLinkInvalid, network.ToString());
                }
            }

            return links;
        }

        SortedDictionary<string, string> Tokens()
        {
            var tokens = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var color = input.PrimaryColor?.Trim().ToLowerInvariant();

            // The theme's own colour is not stored, so that the site follows the theme if it changes.
            if (string.IsNullOrEmpty(color) || color == defaultColor)
            {
                return tokens;
            }

            if (!ThemeColor.IsValid(color))
            {
                Fail(ContentErrors.ColorInvalid, nameof(input.PrimaryColor));
            }
            else if (!ThemeColor.IsReadableWithWhite(color))
            {
                Fail(ContentErrors.ColorUnreadable, nameof(input.PrimaryColor));
            }

            tokens.Add(SiteSettingsJson.PrimaryColorToken, color);
            return tokens;
        }
    }

    [GeneratedRegex(@"[\s()\-]")]
    private static partial Regex PhoneSeparators();

    // Also short national numbers, which have four or five digits.
    [GeneratedRegex(@"^[0-9]{4,15}\z")]
    private static partial Regex PhoneDigits();
}
