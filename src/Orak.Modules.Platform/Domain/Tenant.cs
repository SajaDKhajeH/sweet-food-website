using System.Text;
using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Platform.Domain;

/// <summary>One customer site.</summary>
internal sealed class Tenant : Entity, IPlatformOwned
{
    internal const int NameMaxLength = 200;
    internal const int ReasonMaxLength = 500;

    private Tenant()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string Slug { get; private set; } = string.Empty;

    public Vertical Vertical { get; private set; }

    public TenantStatus Status { get; private set; }

    public DateTimeOffset? ActivatedAt { get; private set; }

    public string? SuspendedReason { get; private set; }

    internal static Result<Tenant> Create(string? name, string? slug, Vertical vertical)
    {
        if (!Enum.IsDefined(vertical))
        {
            throw new ArgumentOutOfRangeException(nameof(vertical), vertical, "Unknown vertical.");
        }

        var validName = ValidateName(name);
        if (!validName.IsSuccess)
        {
            return Result.Failure<Tenant>(validName.Error!);
        }

        var validSlug = TenantSlug.Validate(slug);
        if (!validSlug.IsSuccess)
        {
            return Result.Failure<Tenant>(validSlug.Error!);
        }

        return Result.Success(new Tenant
        {
            Name = validName.Value,
            Slug = validSlug.Value,
            Vertical = vertical,
            Status = TenantStatus.PendingSetup,
        });
    }

    internal Result Activate(DateTimeOffset now)
    {
        if (Status != TenantStatus.PendingSetup)
        {
            return Result.Failure(PlatformErrors.TenantInvalidTransition);
        }

        Status = TenantStatus.Active;
        ActivatedAt = now;
        return Result.Success();
    }

    internal Result Rename(string? name)
    {
        var validName = ValidateName(name);
        if (validName.IsSuccess)
        {
            Name = validName.Value;
        }

        return validName;
    }

    /// <summary>Only during the setup: later the address has been given to visitors and search engines.</summary>
    /// <param name="slug">Valid and free.</param>
    internal Result ChangeSlug(string slug)
    {
        if (Status != TenantStatus.PendingSetup)
        {
            return Result.Failure(PlatformErrors.SlugFixed);
        }

        Slug = slug;
        return Result.Success();
    }

    /// <summary>Takes the site offline and closes the CMS to its users. Nothing is deleted.</summary>
    /// <param name="reason">Valid, see <see cref="ValidateReason"/>.</param>
    internal Result Suspend(string reason)
    {
        if (Status is not (TenantStatus.PendingSetup or TenantStatus.Active))
        {
            return Result.Failure(PlatformErrors.TenantInvalidTransition);
        }

        Status = TenantStatus.Suspended;
        SuspendedReason = reason;
        return Result.Success();
    }

    /// <summary>The site is given up: its addresses lead nowhere. Nothing is deleted.</summary>
    internal Result Archive()
    {
        if (Status == TenantStatus.Archived)
        {
            return Result.Failure(PlatformErrors.TenantInvalidTransition);
        }

        Status = TenantStatus.Archived;
        SuspendedReason = null;
        return Result.Success();
    }

    /// <summary>Back to where a suspended or archived tenant was: in setup if it was never activated.</summary>
    internal Result Reactivate()
    {
        if (Status is not (TenantStatus.Suspended or TenantStatus.Archived))
        {
            return Result.Failure(PlatformErrors.TenantInvalidTransition);
        }

        Status = ActivatedAt is null ? TenantStatus.PendingSetup : TenantStatus.Active;
        SuspendedReason = null;
        return Result.Success();
    }

    /// <returns>The normalized reason of a status change.</returns>
    internal static Result<string> ValidateReason(string? reason)
    {
        var normalized = PersianText.Normalize(reason);
        if (!HasLetterOrDigit(normalized))
        {
            return Result.Failure<string>(PlatformErrors.ReasonRequired);
        }

        return normalized.Length > ReasonMaxLength
            ? Result.Failure<string>(PlatformErrors.ReasonTooLong)
            : Result.Success(normalized);
    }

    private static Result<string> ValidateName(string? name)
    {
        var normalized = PersianText.Normalize(name);
        if (!HasLetterOrDigit(normalized))
        {
            return Result.Failure<string>(PlatformErrors.NameRequired);
        }

        return normalized.Length > NameMaxLength
            ? Result.Failure<string>(PlatformErrors.NameTooLong)
            : Result.Success(normalized);
    }

    // Joiners and direction marks survive trimming but display as nothing.
    private static bool HasLetterOrDigit(string text) => text.EnumerateRunes().Any(Rune.IsLetterOrDigit);
}
