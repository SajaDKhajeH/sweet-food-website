using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>The shop settings page of the CMS. For the tenant owner only (SECURITY.md §3).</summary>
public sealed class ShopSettingsService(
    OrakDbContext db,
    ITenantContext tenantContext,
    IPermissionGuard guard,
    IAuditService audit,
    IMediaReader media,
    IMediaUsageWriter mediaUsage,
    IDataProtectionProvider protection,
    PaymentGateways gateways,
    LoginCodeDelivery loginCodes,
    TenantModules modules,
    ICacheInvalidationPublisher cache)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    public async Task<Result<ShopSettingsInput>> GetAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditShopSettings) is { IsSuccess: false } denied)
        {
            return Result.Failure<ShopSettingsInput>(denied.Error!);
        }

        return Result.Success(ToInput(await db.Set<ShopSettings>().AsNoTracking().SingleOrDefaultAsync(ct)));
    }

    /// <returns>The settings as stored, to go on editing with.</returns>
    public async Task<Result<ShopSettingsInput>> SaveAsync(ShopSettingsInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditShopSettings) is { IsSuccess: false } denied)
        {
            return Result.Failure<ShopSettingsInput>(denied.Error!);
        }

        var validated = ShopSettingsValidator.Validate(input, modules.Has(VerticalModule.Clothing));
        if (!validated.IsSuccess)
        {
            return Result.Failure<ShopSettingsInput>(validated.Error!);
        }

        var values = validated.Value;
        if (values.HeroMediaId is { } hero && (await media.FindAsync([hero], ct)).Count == 0)
        {
            return Result.Failure<ShopSettingsInput>(ShopErrors.ImageNotFound.For(nameof(input.HeroMediaId)));
        }

        if (values.ShowsLoginCode && !loginCodes.CanBeShown)
        {
            return Result.Failure<ShopSettingsInput>(ShopErrors.LoginCodeStaysHidden.For(nameof(input.ShowsLoginCode)));
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var settings = await db.Set<ShopSettings>().SingleOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new ShopSettings();
            db.Add(settings);
        }
        else if (input.Version is null || !settings.RowVersion.AsSpan().SequenceEqual(input.Version))
        {
            return Result.Failure<ShopSettingsInput>(ShopErrors.SettingsConflict);
        }

        settings.Apply(values);
        if (values.MerchantCode is not null)
        {
            settings.SetGatewayCredentials(
                GatewayCredentials.For(protection, tenantContext.TenantId!.Value).Protect(values.MerchantCode));
        }
        else if (input.RemoveMerchantCode)
        {
            settings.SetGatewayCredentials(null);
        }

        Error? problem = null;
        foreach (var (method, wanted, typed, name) in new[]
        {
            (OnlinePaymentMethod.SnappPay, values.SnappPay, input.SnappPay, nameof(input.SnappPay)),
            (OnlinePaymentMethod.Digipay, values.Digipay, input.Digipay, nameof(input.Digipay)),
        })
        {
            if (wanted.Credentials is { } credentials)
            {
                settings.SetGatewayCredentials(
                    GatewayCredentials.For(protection, tenantContext.TenantId!.Value, method).Protect(credentials.Write()), method);
            }
            else if (typed.RemoveCredentials)
            {
                settings.SetGatewayCredentials(null, method);
            }

            if (wanted.IsOffered && (settings.CredentialsOf(method) is null || gateways.For(method) is null))
            {
                problem ??= ShopErrors.InstallmentNeedsCodes.For($"{name}.{nameof(InstallmentInput.IsOffered)}");
            }
        }

        if (problem is not null)
        {
            return Result.Failure<ShopSettingsInput>(problem);
        }

        if (settings.IsOnlineOrderingEnabled && !gateways.IsEnabled)
        {
            return Result.Failure<ShopSettingsInput>(ShopErrors.OrderingUnavailable.For(nameof(input.IsOnlineOrderingEnabled)));
        }

        if (settings.IsOnlineOrderingEnabled && await OnlineOrdering.FindMissingAsync(db, settings, ct) is { } missing)
        {
            return Result.Failure<ShopSettingsInput>(missing.For(nameof(input.IsOnlineOrderingEnabled)));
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
            "ShopSettings.Updated",
            nameof(ShopSettings),
            settings.Id,
            new Dictionary<string, string>
            {
                ["fields"] = changed,
                ["onlineOrdering"] = settings.IsOnlineOrderingEnabled.ToString(),
            }));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        Guid[] images = settings.HeroMediaId is { } shown ? [shown] : [];
        if (!await mediaUsage.SetAsync(nameof(ShopSettings), settings.Id, images, ct))
        {
            // Deleted since that was checked.
            return Result.Failure<ShopSettingsInput>(ShopErrors.ImageNotFound.For(nameof(input.HeroMediaId)));
        }

        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<ShopSettingsInput>(ShopErrors.SettingsConflict);
        }

        return Result.Success(ToInput(settings));
    }

    private InstallmentInput ToInput(ShopSettings? settings, OnlinePaymentMethod method, bool? isOffered) => new()
    {
        IsOffered = isOffered ?? false,
        HasCredentials = settings?.CredentialsOf(method) is not null,
        IsAvailable = gateways.For(method) is not null,
    };

    private ShopSettingsInput ToInput(ShopSettings? settings) => new()
    {
        HeroTitle = settings?.HeroTitle,
        HeroText = settings?.HeroText,
        HeroMediaId = settings?.HeroMediaId,
        HasMerchantCode = settings?.GatewayCredentialsProtected is not null,
        SnappPay = ToInput(settings, OnlinePaymentMethod.SnappPay, settings?.OffersSnappPay),
        Digipay = ToInput(settings, OnlinePaymentMethod.Digipay, settings?.OffersDigipay),
        ENamadId = settings?.ENamadId,
        ENamadCode = settings?.ENamadCode,
        ENamadProof = settings?.ENamadProof,
        IsOnlineOrderingEnabled = settings?.IsOnlineOrderingEnabled ?? false,
        ShowsLoginCode = loginCodes.CanBeShown && settings?.ShowsLoginCode == true,
        CanShowLoginCode = loginCodes.CanBeShown,
        LowStockQuantity = settings?.LowStockQuantity is { } low ? PersianNumber.Format(low) : null,
        TakesDeposit = settings?.DepositPercent is not null,
        DepositPercent = settings?.DepositPercent is { } percent ? PersianNumber.Format(percent) : null,
        OffersStockAlerts = settings?.OffersStockAlerts ?? true,
        OffersReviews = settings?.OffersReviews ?? true,
        Version = settings?.RowVersion,
    };
}
