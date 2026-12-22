using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

/// <param name="Search">Part of the name, the slug or any host.</param>
/// <param name="Vertical">Null for every vertical.</param>
/// <param name="Status">Null for every status.</param>
public sealed record TenantFilter(string? Search = null, Vertical? Vertical = null, TenantStatus? Status = null);
