using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Domain;

/// <summary>A host name that leads to a tenant's public site. Only an <see cref="DomainStatus.Active"/> one does.</summary>
internal sealed class TenantDomain : Entity, IPlatformOwned
{
    internal const int VerificationTokenMaxLength = 64;
    internal const int FailureReasonMaxLength = 500;

    private TenantDomain()
    {
    }

    public Guid TenantId { get; private set; }

    public string Hostname { get; private set; } = string.Empty;

    public DomainKind Kind { get; private set; }

    public DomainStatus Status { get; private set; }

    public bool IsPrimary { get; private set; }

    /// <summary>Proves ownership of a custom domain; a platform subdomain needs none.</summary>
    public string? VerificationToken { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public DateTimeOffset? CertificateExpiresAt { get; private set; }

    public DateTimeOffset? LastCheckAt { get; private set; }

    public string? FailureReason { get; private set; }

    /// <summary>The address every tenant has from the start: active, and primary until a custom domain replaces it.</summary>
    internal static TenantDomain ForPlatform(Tenant tenant, string platformDomain) => new()
    {
        TenantId = tenant.Id,
        Hostname = PlatformHost(tenant, platformDomain),
        Kind = DomainKind.PlatformSubdomain,
        Status = DomainStatus.Active,
        IsPrimary = true,
    };

    /// <param name="tenant">The owner.</param>
    /// <param name="hostname">As <see cref="HostName.Normalize"/> spells it, outside the platform domain.</param>
    internal static TenantDomain ForCustom(Tenant tenant, string hostname) => new()
    {
        TenantId = tenant.Id,
        Hostname = hostname,
        Kind = DomainKind.Custom,
        Status = DomainStatus.PendingVerification,
    };

    /// <summary>Follows a changed slug.</summary>
    internal void MoveOnPlatform(Tenant tenant, string platformDomain) => Hostname = PlatformHost(tenant, platformDomain);

    /// <summary>An operator vouches for ownership, DNS and certificate (DOMAIN-MANAGEMENT.md §5).</summary>
    internal void ActivateAsPrimary(DateTimeOffset now)
    {
        Status = DomainStatus.Active;
        VerifiedAt ??= now;
        FailureReason = null;
        IsPrimary = true;
    }

    internal void StopBeingPrimary() => IsPrimary = false;

    private static string PlatformHost(Tenant tenant, string platformDomain) => HostName.Normalize($"{tenant.Slug}.{platformDomain}")
        ?? throw new ArgumentException("Not a host name.", nameof(platformDomain));
}
