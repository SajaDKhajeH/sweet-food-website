using System.Text.RegularExpressions;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

internal static partial class ShopSettingsValidator
{
    /// <param name="input">The form.</param>
    /// <param name="hasSizes">Whether the shop sells clothing; any other one sews nothing and has no sizes.</param>
    /// <returns>The values to store, or the first problem with its <see cref="ShopErrors.Field"/>.</returns>
    public static Result<ShopSettingsValues> Validate(ShopSettingsInput input, bool hasSizes = false)
    {
        var fields = new CatalogFields();
        var heroTitle = fields.Text(input.HeroTitle, ShopSettingsInput.NameMaxLength, nameof(input.HeroTitle));
        var heroText = fields.Text(input.HeroText, ShopSettingsInput.TextMaxLength, nameof(input.HeroText));

        var merchantCode = fields.Text(input.MerchantCode, ShopSettingsInput.CodeMaxLength, nameof(input.MerchantCode));
        if (merchantCode is not null && !Code().IsMatch(merchantCode))
        {
            fields.Fail(ShopErrors.MerchantCodeInvalid, nameof(input.MerchantCode));
        }

        var snappPay = Installment(input.SnappPay, nameof(input.SnappPay), fields);
        var digipay = Installment(input.Digipay, nameof(input.Digipay), fields);

        var badgeId = fields.Text(input.ENamadId, ShopSettingsInput.CodeMaxLength, nameof(input.ENamadId));
        var badgeCode = fields.Text(input.ENamadCode, ShopSettingsInput.CodeMaxLength, nameof(input.ENamadCode));
        if (badgeId is null ? badgeCode is not null : !Digits().IsMatch(badgeId))
        {
            fields.Fail(ShopErrors.TrustBadgeInvalid, nameof(input.ENamadId));
        }

        if (badgeId is not null && (badgeCode is null || !Code().IsMatch(badgeCode)))
        {
            fields.Fail(ShopErrors.TrustBadgeInvalid, nameof(input.ENamadCode));
        }

        var proof = fields.Text(input.ENamadProof, ShopSettingsInput.TextMaxLength, nameof(input.ENamadProof));
        if (proof is not null)
        {
            proof = ProofIn().Match(proof) is { Success: true } match ? match.Groups["code"].Value : proof;
            if (proof.Length > ShopSettingsInput.CodeMaxLength || !Code().IsMatch(proof))
            {
                fields.Fail(ShopErrors.DomainProofInvalid, nameof(input.ENamadProof));
            }
        }

        decimal? lowStock = null;
        if (!string.IsNullOrWhiteSpace(input.LowStockQuantity))
        {
            if (SaleQuantity.TryParse(input.LowStockQuantity, out var quantity))
            {
                // None left is sold out, not low.
                lowStock = quantity == 0 ? null : quantity;
            }
            else
            {
                fields.Fail(ShopErrors.LowStockInvalid, nameof(input.LowStockQuantity));
            }
        }

        int? deposit = null;
        if (hasSizes && input.TakesDeposit)
        {
            if (PersianNumber.TryParse(input.DepositPercent, out var percent)
                && percent is >= Deposit.MinPercent and <= Deposit.MaxPercent
                && decimal.IsInteger(percent))
            {
                deposit = (int)percent;
            }
            else
            {
                fields.Fail(ShopErrors.DepositPercentInvalid, nameof(input.DepositPercent));
            }
        }

        var values = new ShopSettingsValues(
            heroTitle,
            heroText,
            input.HeroMediaId,
            badgeId,
            badgeCode,
            proof,
            input.IsOnlineOrderingEnabled,
            input.ShowsLoginCode,
            lowStock,
            deposit,
            !hasSizes || input.OffersStockAlerts,
            input.OffersReviews,
            merchantCode,
            snappPay,
            digipay);
        return fields.Error is { } error ? Result.Failure<ShopSettingsValues>(error) : Result.Success(values);
    }

    /// <summary>The codes are taken as they are, apart from spaces around them: a password is no text to normalize.</summary>
    private static InstallmentValues Installment(InstallmentInput input, string name, CatalogFields fields)
    {
        (string Field, string Value)[] codes =
        [
            (nameof(input.ClientId), input.ClientId?.Trim() ?? string.Empty),
            (nameof(input.ClientSecret), input.ClientSecret?.Trim() ?? string.Empty),
            (nameof(input.UserName), input.UserName?.Trim() ?? string.Empty),
            (nameof(input.Password), input.Password?.Trim() ?? string.Empty),
        ];
        if (Array.TrueForAll(codes, c => c.Value.Length == 0))
        {
            return new InstallmentValues(input.IsOffered, null);
        }

        foreach (var (field, value) in codes)
        {
            // A colon ends the id where the two are sent together.
            if (value.Length is 0 or > ShopSettingsInput.CodeMaxLength
                || !value.All(c => c is > ' ' and <= '~')
                || (field == nameof(input.ClientId) && value.Contains(':', StringComparison.Ordinal)))
            {
                fields.Fail(ShopErrors.InstallmentCodeInvalid, $"{name}.{field}");
            }
        }

        return new InstallmentValues(
            input.IsOffered, new InstallmentCredentials(codes[0].Value, codes[1].Value, codes[2].Value, codes[3].Value));
    }

    [GeneratedRegex(@"\A[A-Za-z0-9-]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex Code();

    // What e-Namad shows is copied whole: the meta tag, or the name of the file.
    [GeneratedRegex("""\A(<meta\b[^>]*\bcontent\s*=\s*["'](?<code>[A-Za-z0-9-]+)["'][^>]*>|(?<code>[A-Za-z0-9-]+)\.txt)\z""", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ProofIn();

    [GeneratedRegex(@"\A[0-9]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex Digits();
}
