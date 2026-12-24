using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Studio.Automation;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Studio.Services;

/// <summary>The settings page of a studio. For the tenant owner only (SECURITY.md §3).</summary>
public sealed class StudioSettingsService(
    OrakDbContext db,
    ITenantContext tenantContext,
    IPermissionGuard guard,
    IAuditService audit,
    IMediaUsageWriter mediaUsage,
    IDataProtectionProvider protection,
    ViewingCodeDelivery codes,
    IOptions<StudioOptions> options,
    ICacheInvalidationPublisher cache,
    BookingAddressRefresh booking)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = StudioErrors.Field;

    private const int KeyMaxLength = 200;

    public async Task<Result<StudioSettingsInput>> GetAsync(CancellationToken ct) =>
        guard.Require(Permission.EditStudioSettings) is { IsSuccess: false } denied
            ? Result.Failure<StudioSettingsInput>(denied.Error!)
            : Result.Success(ToInput(await db.Set<StudioSettings>().AsNoTracking().SingleOrDefaultAsync(ct)));

    /// <returns>The settings as stored, to go on editing with.</returns>
    public async Task<Result<StudioSettingsInput>> SaveAsync(StudioSettingsInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditStudioSettings) is { IsSuccess: false } denied)
        {
            return Result.Failure<StudioSettingsInput>(denied.Error!);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var settings = await db.Set<StudioSettings>().SingleOrDefaultAsync(ct);
        var fields = new StudioFields();
        var values = await ReadAsync(input, settings, fields, ct);
        if (fields.Error is { } error)
        {
            return Result.Failure<StudioSettingsInput>(error);
        }

        if (settings is null)
        {
            settings = new StudioSettings();
            db.Add(settings);
        }
        else if (input.Version is null || !settings.RowVersion.AsSpan().SequenceEqual(input.Version))
        {
            return Result.Failure<StudioSettingsInput>(StudioErrors.Conflict);
        }

        settings.Apply(values);
        if (values.AutomationKey is not null)
        {
            settings.SetAutomationKey(AutomationKey.Protect(protection, tenantContext.TenantId!.Value, values.AutomationKey));
        }
        else if (input.RemoveAutomationKey)
        {
            settings.SetAutomationKey(null);
        }

        var entry = db.Entry(settings);
        if (entry.State == EntityState.Unchanged)
        {
            return Result.Success(ToInput(settings));
        }

        // Which fields, never their values: one of them is a secret.
        var changed = entry.State == EntityState.Added
            ? "*"
            : string.Join(',', entry.Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name));
        audit.Record(new AuditEntry(
            "StudioSettings.Updated", nameof(StudioSettings), settings.Id, new Dictionary<string, string> { ["fields"] = changed }));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        Guid?[] images = [settings.HeroMediaId, settings.AboutMediaId];
        if (!await mediaUsage.SetAsync(
            nameof(StudioSettings), settings.Id, [.. images.OfType<Guid>(), .. RichText.ImageIds(settings.AboutHtml)], ct))
        {
            return Result.Failure<StudioSettingsInput>(StudioErrors.ImageNotFound.For(nameof(input.HeroMediaId)));
        }

        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<StudioSettingsInput>(StudioErrors.Conflict);
        }

        if (values.AutomationKey is not null)
        {
            // At once, so that the owner sees what the new key gives, and their next save does not meet the change of a later run.
            await booking.RunAsync(settings.TenantId, ct);
            settings = await db.Set<StudioSettings>().AsNoTracking().SingleAsync(ct);
        }

        return Result.Success(ToInput(settings));
    }

    private async Task<StudioSettingsValues> ReadAsync(
        StudioSettingsInput input, StudioSettings? stored, StudioFields fields, CancellationToken ct)
    {
        var title = fields.Text(input.HeroTitle, StudioText.TitleMaxLength, nameof(input.HeroTitle));
        var text = fields.Text(input.HeroText, StudioText.TextMaxLength, nameof(input.HeroText));
        if (input.ShowreelFilmId is { } film && !await db.Set<Film>().AnyAsync(f => f.Id == film && f.IsPublic, ct))
        {
            fields.Fail(StudioErrors.FilmNotPublic, nameof(input.ShowreelFilmId));
        }

        var figures = new List<StudioFigure>();
        foreach (var figure in input.Figures.Take(StudioSettingsInput.FigureCount))
        {
            var number = fields.Text(figure.Number, StudioText.ShortMaxLength / 5, nameof(input.Figures));
            var label = fields.Text(figure.Label, StudioText.ShortMaxLength, nameof(input.Figures));
            if (number is not null && label is not null)
            {
                figures.Add(new StudioFigure(number, label));
            }
            else if (number is not null || label is not null)
            {
                fields.Fail(StudioErrors.FigureIncomplete, nameof(input.Figures));
            }
        }

        var about = fields.Html(input.AboutHtml, nameof(input.AboutHtml));
        var booking = fields.Text(input.BookingAddress, StudioText.AddressMaxLength, nameof(input.BookingAddress));
        if (booking is not null && !WebAddress.IsHttps(booking))
        {
            fields.Fail(StudioErrors.AddressInvalid, nameof(input.BookingAddress));
        }

        if (!PersianNumber.TryParse(input.LinkDays, out var days) || days != Math.Truncate(days) || days is < 1 or > StudioSettingsInput.MaxLinkDays)
        {
            fields.Fail(StudioErrors.LinkDaysInvalid, nameof(input.LinkDays));
            days = StudioSettings.DefaultLinkDays;
        }

        if (input.ShowsViewingCode && !codes.CanBeShown)
        {
            fields.Fail(StudioErrors.CodeStaysHidden, nameof(input.ShowsViewingCode));
        }

        var key = string.IsNullOrWhiteSpace(input.AutomationKey) ? null : input.AutomationKey.Trim();
        if (key is not null && (key.Length > KeyMaxLength || !key.All(c => char.IsBetween(c, '!', '~'))))
        {
            fields.Fail(StudioErrors.AutomationKeyInvalid, nameof(input.AutomationKey));
        }

        var hasKey = key is not null || (stored?.AutomationKeyProtected is not null && !input.RemoveAutomationKey);
        if (input.SendsToAutomation && (options.Value.AutomationAddress is null || !hasKey))
        {
            fields.Fail(StudioErrors.AutomationUnavailable, nameof(input.SendsToAutomation));
        }

        return new StudioSettingsValues(
            title,
            text,
            input.HeroMediaId,
            input.ShowreelFilmId,
            about,
            input.AboutMediaId,
            StudioFigures.Write(figures),
            booking,
            (int)days,
            input.ShowsViewingCode,
            input.SendsToAutomation,
            key);
    }

    private StudioSettingsInput ToInput(StudioSettings? settings)
    {
        var figures = StudioFigures.Read(settings?.FiguresJson);
        return new StudioSettingsInput
        {
            HeroTitle = settings?.HeroTitle,
            HeroText = settings?.HeroText,
            HeroMediaId = settings?.HeroMediaId,
            ShowreelFilmId = settings?.ShowreelFilmId,
            AboutHtml = settings?.AboutHtml,
            AboutMediaId = settings?.AboutMediaId,
            Figures =
            [
                .. Enumerable.Range(0, StudioSettingsInput.FigureCount).Select(i => new StudioFigureInput
                {
                    Number = FaDigits.ToPersian(figures.ElementAtOrDefault(i)?.Number),
                    Label = figures.ElementAtOrDefault(i)?.Label,
                }),
            ],
            BookingAddress = settings?.BookingAddress,
            IsBookingFromSystem = settings?.IsBookingFromSystem ?? false,
            SystemBookingAddress = settings?.SystemBookingAddress,
            LinkDays = FaDigits.ToPersian((settings?.LinkDays ?? StudioSettings.DefaultLinkDays).ToString(CultureInfo.InvariantCulture)),
            ShowsViewingCode = codes.CanBeShown && settings?.ShowsViewingCode == true,
            CanShowViewingCode = codes.CanBeShown,
            SendsToAutomation = settings?.SendsToAutomation ?? false,
            CanSendToAutomation = options.Value.AutomationAddress is not null,
            HasAutomationKey = settings?.AutomationKeyProtected is not null,
            Version = settings?.RowVersion,
        };
    }
}
