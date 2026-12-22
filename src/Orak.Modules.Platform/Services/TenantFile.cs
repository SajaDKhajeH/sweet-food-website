using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

/// <summary>One tenant as the SuperAdmin sees it.</summary>
public sealed record TenantFile(
    Guid Id,
    string Name,
    string Slug,
    Vertical Vertical,
    TenantStatus Status,
    string? SuspendedReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ActivatedAt,
    IReadOnlyList<TenantFileDomain> Domains);
