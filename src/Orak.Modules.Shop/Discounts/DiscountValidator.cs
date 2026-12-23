using System.Globalization;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Shop.Discounts;

internal static class DiscountValidator
{
    private const int MaxLimit = 1_000_000;

    // Room for the whole calendar of the form, and never the end of what a date can hold.
    private static readonly DateOnly LastDay = new(2100, 1, 1);

    /// <returns>The values to store, or the first problem with its <see cref="ShopErrors.Field"/>.</returns>
    public static Result<DiscountValues> Validate(DiscountInput input)
    {
        // In the order of the form, so that the first problem is the one highest on the page.
        var fields = new CatalogFields();
        var name = fields.Name(input.Name, nameof(input.Name));
        if (name.Length > DiscountInput.NameMaxLength)
        {
            fields.Fail(ShopErrors.TextTooLong, nameof(input.Name));
        }

        var isCode = input.Kind == DiscountKind.Code;
        var isOrder = isCode || input.Kind == DiscountKind.Cart;
        var code = isCode ? DiscountCode.Normalize(input.Code) : null;
        if (code is not null && !DiscountCode.IsValid(code))
        {
            fields.Fail(ShopErrors.DiscountCodeInvalid, nameof(input.Code));
        }

        var valueKind = input.Kind == DiscountKind.Quantity || !Enum.IsDefined(input.ValueKind)
            || (input.ValueKind == DiscountValueKind.FreeShipping && !isCode)
            ? DiscountValueKind.Percent
            : input.ValueKind;
        decimal? value = null;
        if (valueKind == DiscountValueKind.Amount)
        {
            value = Toman(input.AmountToman, nameof(input.AmountToman), isRequired: true);
        }
        else if (valueKind == DiscountValueKind.Percent && input.Kind != DiscountKind.Quantity)
        {
            value = Percent(input.Percent, nameof(input.Percent));
        }

        var tiers = input.Kind == DiscountKind.Quantity ? Tiers() : [];
        var most = isOrder && valueKind == DiscountValueKind.Percent
            ? Toman(input.MaxAmountToman, nameof(input.MaxAmountToman), isRequired: false)
            : null;
        var least = isOrder ? Toman(input.MinGoodsToman, nameof(input.MinGoodsToman), isRequired: !isCode) : null;

        var targets = input.Scope switch
        {
            DiscountScope.Categories => input.CategoryIds,
            DiscountScope.Products => input.ProductIds,
            _ => [],
        };
        if (input.Scope != DiscountScope.All && targets.Distinct().Count() is 0 or > DiscountInput.MaxTargets)
        {
            fields.Fail(
                ShopErrors.DiscountTargetsRequired,
                input.Scope == DiscountScope.Categories ? nameof(input.CategoryIds) : nameof(input.ProductIds));
        }

        var start = Moment(input.StartDate, input.StartTime, isEnd: false, nameof(input.StartDate), nameof(input.StartTime));
        var end = Moment(input.EndDate, input.EndTime, isEnd: true, nameof(input.EndDate), nameof(input.EndTime));
        if (end <= start)
        {
            fields.Fail(ShopErrors.DiscountEndsBeforeStart, nameof(input.EndDate));
        }

        var uses = isCode ? Limit(input.MaxUses, nameof(input.MaxUses)) : null;
        var usesPerBuyer = isCode ? Limit(input.MaxUsesPerBuyer, nameof(input.MaxUsesPerBuyer)) : null;
        string? mobile = null;
        if (isCode && !string.IsNullOrWhiteSpace(input.BuyerMobile) && !MobileNumber.TryNormalize(input.BuyerMobile, out mobile))
        {
            fields.Fail(ShopErrors.CheckoutMobileInvalid, nameof(input.BuyerMobile));
        }

        return fields.Error is { } error
            ? Result.Failure<DiscountValues>(error)
            : Result.Success(new DiscountValues(
                name,
                valueKind,
                value,
                most,
                least,
                Enum.IsDefined(input.Scope) ? input.Scope : DiscountScope.All,
                [.. targets.Distinct()],
                input.Kind == DiscountKind.Quantity ? input.SaleUnit : null,
                tiers,
                start,
                end,
                input.IsActive,
                code,
                uses,
                usesPerBuyer,
                isCode && input.IsFirstPurchaseOnly,
                mobile,
                isOrder && input.IncludesDiscounted));

        decimal Percent(string? text, string field)
        {
            if (TryPercent(text, out var percent))
            {
                return percent;
            }

            fields.Fail(ShopErrors.DiscountPercentInvalid, field);
            return 0;
        }

        // In Rial.
        decimal? Toman(string? text, string field, bool isRequired)
        {
            if (string.IsNullOrWhiteSpace(text) && !isRequired)
            {
                return null;
            }

            if (PersianNumber.TryParse(text, out var toman)
                && toman is > 0 and <= ShopProductValidator.MaxPriceToman && decimal.IsInteger(toman))
            {
                return toman * ShopProductValidator.RialPerToman;
            }

            fields.Fail(ShopErrors.DiscountAmountInvalid, field);
            return null;
        }

        int? Limit(string? text, string field)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            if (PersianNumber.TryParse(text, out var limit) && limit is > 0 and <= MaxLimit && decimal.IsInteger(limit))
            {
                return (int)limit;
            }

            fields.Fail(ShopErrors.DiscountLimitInvalid, field);
            return null;
        }

        // Each needs more than the one before it and gives more.
        List<(decimal From, decimal Percent)> Tiers()
        {
            var read = new List<(decimal From, decimal Percent)>();
            var typed = input.Tiers.Where(t => !string.IsNullOrWhiteSpace(t.From) || !string.IsNullOrWhiteSpace(t.Percent)).ToList();
            var isRight = typed.Count is > 0 and <= DiscountInput.MaxTiers && Enum.IsDefined(input.SaleUnit);
            foreach (var tier in typed)
            {
                isRight &= SaleQuantity.TryParse(tier.From, out var from) & TryPercent(tier.Percent, out var percent);
                isRight &= from > 0 && (input.SaleUnit == SaleUnit.Metre || decimal.IsInteger(from));
                isRight &= read.Count == 0 || (from > read[^1].From && percent > read[^1].Percent);
                read.Add((from, percent));
            }

            if (!isRight)
            {
                fields.Fail(ShopErrors.DiscountTiersInvalid, nameof(input.Tiers));
            }

            return read;
        }

        DateTimeOffset? Moment(string? date, string? time, bool isEnd, string dateField, string timeField)
        {
            if (string.IsNullOrWhiteSpace(date))
            {
                if (!string.IsNullOrWhiteSpace(time))
                {
                    fields.Fail(ShopErrors.DiscountTimeInvalid, dateField);
                }

                return null;
            }

            if (!JalaliDate.TryParse(date, out var day) || day > LastDay)
            {
                fields.Fail(ShopErrors.DiscountTimeInvalid, dateField);
                return null;
            }

            if (string.IsNullOrWhiteSpace(time))
            {
                return TehranTime.StartOf(isEnd ? day.AddDays(1) : day);
            }

            if (!TimeOnly.TryParseExact(
                PersianText.Normalize(time), ["H:mm", "%H"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock))
            {
                fields.Fail(ShopErrors.DiscountTimeInvalid, timeField);
                return null;
            }

            return TehranTime.StartOf(day) + clock.ToTimeSpan();
        }
    }

    private static bool TryPercent(string? text, out decimal percent) =>
        PersianNumber.TryParse(PersianText.Normalize(text).Trim('%', '\u066A', ' '), out percent)
        && percent is >= 1 and <= DiscountMath.Most && decimal.IsInteger(percent);
}
