using System.Text.RegularExpressions;
using Orak.Modules.Shop.Domain;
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
            merchantCode);
        return fields.Error is { } error ? Result.Failure<ShopSettingsValues>(error) : Result.Success(values);
    }

    [GeneratedRegex(@"\A[A-Za-z0-9-]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex Code();

    // What e-Namad shows is copied whole: the meta tag, or the name of the file.
    [GeneratedRegex("""\A(<meta\b[^>]*\bcontent\s*=\s*["'](?<code>[A-Za-z0-9-]+)["'][^>]*>|(?<code>[A-Za-z0-9-]+)\.txt)\z""", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ProofIn();

    [GeneratedRegex(@"\A[0-9]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex Digits();
}
