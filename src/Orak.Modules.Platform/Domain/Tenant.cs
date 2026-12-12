using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Platform.Domain;

/// <summary>One customer site.</summary>
public sealed class Tenant : Entity, IPlatformOwned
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
        if (normalizedName.Length is 0 or > NameMaxLength)
        {
            return Result.Failure<Tenant>(
                normalizedName.Length == 0 ? PlatformErrors.NameRequired : PlatformErrors.NameTooLong);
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
