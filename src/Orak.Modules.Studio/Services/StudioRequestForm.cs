using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Services;

/// <summary>Takes requests from visitors of the site (STUDIO.md §4).</summary>
public sealed class StudioRequestForm(
    OrakDbContext db,
    StudioRequestWriter writer,
    StudioMessages messages,
    ITenantContext tenantContext,
    IClientIpHashProvider clientIp,
    IOptions<RateLimitOptions> limits,
    TimeProvider clock)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = StudioErrors.Field;

    /// <summary>Each one sends a message to a number that anybody can type.</summary>
    internal const int MaxPerDayPerMobile = 3;

    /// <summary>Many visitors share the address of their mobile carrier.</summary>
    internal const int MaxPerDayPerAddress = 20;

    /// <summary>What a page says about a form that was open for too long.</summary>
    public static Error Expired => StudioErrors.FormExpired;

    /// <param name="formId">From the token of the form.</param>
    /// <param name="input">As typed.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The code of the request.</returns>
    public async Task<Result<string>> SubmitAsync(Guid formId, StudioRequestInput input, CancellationToken ct)
    {
        var validated = await StudioRequestValidator.ValidateAsync(db, input, ct);
        if (!validated.IsSuccess)
        {
            return Result.Failure<string>(validated.Error!);
        }

        // One after the other, or requests that come at the same moment would not see each other in the limits.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await TryEnterAsync(ct))
        {
            return Result.Failure<string>(StudioErrors.TooManyRequests);
        }

        var (mobile, address, since) = (validated.Value.Mobile, clientIp.GetIpHash(), clock.GetUtcNow() - TimeSpan.FromDays(1));
        var lastHour = since + TimeSpan.FromHours(23);
        var recent = db.Set<StudioRequest>()
            .Where(r => r.CreatedAt > since && r.Source == StudioRequestSource.Site && r.FormId != formId);
        if (await recent.CountAsync(r => r.Mobile == mobile, ct) >= MaxPerDayPerMobile
            || await recent.CountAsync(r => r.CreatedAt > lastHour, ct) >= limits.Value.FormsPerHourPerTenant
            || (address is not null && await recent.CountAsync(r => r.IpHash == address, ct) >= MaxPerDayPerAddress))
        {
            return Result.Failure<string>(StudioErrors.TooManyRequests);
        }

        var (_, code) = await writer.AddAsync(
            formId, StudioRequestSource.Site, validated.Value, address, request => messages.AddNewAsync(request, notifiesCustomer: true, ct), ct);
        await transaction.CommitAsync(ct);
        return Result.Success(code);
    }

    /// <summary>Waits for the other requests of this studio, but not for long. The end of the transaction lets the next one in.</summary>
    private async Task<bool> TryEnterAsync(CancellationToken ct)
    {
        var name = $"studio-request:{tenantContext.TenantId:N}";
        var answers = await db.Database.SqlQuery<int>($"""
            DECLARE @answer int;
            EXEC @answer = sp_getapplock @Resource = {name}, @LockMode = 'Exclusive', @LockTimeout = 5000;
            SELECT @answer AS Value;
            """).ToListAsync(ct);
        return answers.Single() >= 0;
    }
}
