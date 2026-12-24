using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>The page of the CMS for the numbers of the guide of lengths. They belong to the fabrics, so whoever edits those may.</summary>
public sealed class LengthGuideService(
    OrakDbContext db, IPermissionGuard guard, IAuditService audit, ICacheInvalidationPublisher cache, TenantModules modules)
{
    public const decimal MaxLength = 20;
    public const int MaxPercent = 100;

    private const decimal MinLength = 0.1m;

    /// <summary>What the numbers were before anybody changed them, to start again from.</summary>
    public static LengthGuideInput First() => ToInput(true, LengthGuideNumbers.First, null);

    public async Task<Result<LengthGuideInput>> GetAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<LengthGuideInput>(denied.Error!);
        }

        if (modules.Lacks(VerticalModule.Fabric))
        {
            return Result.Failure<LengthGuideInput>(ShopErrors.GuideNotFound);
        }

        var stored = await db.Set<LengthGuide>().AsNoTracking().SingleOrDefaultAsync(ct);
        return Result.Success(stored is null ? First() : ToInput(stored));
    }

    /// <returns>The numbers as stored, to go on editing with.</returns>
    public async Task<Result<LengthGuideInput>> SaveAsync(LengthGuideInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<LengthGuideInput>(denied.Error!);
        }

        if (modules.Lacks(VerticalModule.Fabric))
        {
            return Result.Failure<LengthGuideInput>(ShopErrors.GuideNotFound);
        }

        var validated = Validate(input);
        if (!validated.IsSuccess)
        {
            return Result.Failure<LengthGuideInput>(validated.Error!);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var guide = await db.Set<LengthGuide>().SingleOrDefaultAsync(ct);
        if (guide is null ? input.Version is not null : input.Version is null || !guide.RowVersion.AsSpan().SequenceEqual(input.Version))
        {
            return Result.Failure<LengthGuideInput>(ShopErrors.SettingsConflict);
        }

        if (guide is null)
        {
            guide = new LengthGuide();
            db.Add(guide);
        }

        guide.Apply(input.IsShown, validated.Value.ToJson());
        if (db.Entry(guide).State == EntityState.Unchanged)
        {
            return Result.Success(ToInput(guide));
        }

        audit.Record(new AuditEntry(
            "LengthGuide.Updated",
            nameof(LengthGuide),
            guide.Id,
            new Dictionary<string, string> { ["active"] = guide.IsShown.ToString() }));
        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e is DbUpdateConcurrencyException || input.Version is null)
        {
            // Without a version: two people saved the first numbers at once, and the other one was faster.
            return Result.Failure<LengthGuideInput>(ShopErrors.SettingsConflict);
        }

        return Result.Success(ToInput(guide));
    }

    internal static Result<LengthGuideNumbers> Validate(LengthGuideInput input)
    {
        var fields = new CatalogFields();

        decimal Length(string? text, string field)
        {
            if (!SaleQuantity.TryParse(text, out var length) || length is < MinLength or > MaxLength)
            {
                fields.Fail(ShopErrors.GuideLengthInvalid, field);
            }

            return length;
        }

        int Percent(string? text, string field)
        {
            if (!PersianNumber.TryParse(text, out var percent) || percent > MaxPercent || !decimal.IsInteger(percent))
            {
                fields.Fail(ShopErrors.GuidePercentInvalid, field);
                return 0;
            }

            return (int)percent;
        }

        var garments = new List<GarmentLength>();
        foreach (var (i, first) in LengthGuideNumbers.First.Garments.Index())
        {
            var typed = input.Garments.Find(g => g.Kind == first.Kind) ?? new GarmentLengthInput();
            var wideField = LengthGuideInput.FieldOf(nameof(input.Garments), i, nameof(typed.Wide));
            var narrow = Length(typed.Narrow, LengthGuideInput.FieldOf(nameof(input.Garments), i, nameof(typed.Narrow)));
            var wide = Length(typed.Wide, wideField);
            if (wide > narrow)
            {
                fields.Fail(ShopErrors.GuideWideTakesMore, wideField);
            }

            garments.Add(new(first.Kind, narrow, wide, typed.IsShown));
        }

        var sizes = Enumerable.Range(0, LengthGuideNumbers.SizeCount)
            .Select(i => Percent(
                input.Sizes.ElementAtOrDefault(i)?.Percent, LengthGuideInput.FieldOf(nameof(input.Sizes), i, nameof(SizePercentInput.Percent))))
            .ToList();
        var numbers = new LengthGuideNumbers(garments, sizes, Percent(input.PatternPercent, nameof(input.PatternPercent)));
        return fields.Error is { } error ? Result.Failure<LengthGuideNumbers>(error) : Result.Success(numbers);
    }

    private static LengthGuideInput ToInput(LengthGuide guide) =>
        ToInput(guide.IsShown, LengthGuideNumbers.FromJson(guide.NumbersJson), guide.RowVersion);

    private static LengthGuideInput ToInput(bool isShown, LengthGuideNumbers numbers, byte[]? version) => new()
    {
        IsShown = isShown,
        Garments =
        [
            .. numbers.Garments.Select(g => new GarmentLengthInput
            {
                Kind = g.Kind,
                IsShown = g.IsShown,
                Narrow = PersianNumber.Format(g.Narrow),
                Wide = PersianNumber.Format(g.Wide),
            }),
        ],
        Sizes = [.. numbers.SizePercents.Select(p => new SizePercentInput { Percent = PersianNumber.Format(p) })],
        PatternPercent = PersianNumber.Format(numbers.PatternPercent),
        Version = version,
    };
}
