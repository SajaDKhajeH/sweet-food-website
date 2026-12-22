namespace Orak.SharedKernel.Tenancy;

/// <param name="ThemeId">Null until site settings hold a theme (F-CNT-12).</param>
/// <param name="PrimaryHost">
/// The host of the tenant's own address, which every other host of it redirects to; null when it is not known.
/// </param>
public sealed record TenantInfo(Guid Id, string Slug, string Name, Vertical Vertical, TenantStatus Status, string? ThemeId, string? PrimaryHost = null);
