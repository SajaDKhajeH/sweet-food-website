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
    internal const int SuspendedReasonMaxLength = 500;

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

        var normalizedName = PersianText.Normalize(name);

        // Joiners and direction marks survive trimming but display as nothing.
        if (!normalizedName.EnumerateRunes().Any(Rune.IsLetterOrDigit))
        {
            return Result.Failure<Tenant>(PlatformErrors.NameRequired);
        }

        if (normalizedName.Length > NameMaxLength)
        {
            return Result.Failure<Tenant>(PlatformErrors.NameTooLong);
        }

        var validSlug = TenantSlug.Validate(slug);
        if (!validSlug.IsSuccess)
        {
            return Result.Failure<Tenant>(validSlug.Error!);
        }

        return Result.Success(new Tenant
        {
            Name = normalizedName,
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
}
