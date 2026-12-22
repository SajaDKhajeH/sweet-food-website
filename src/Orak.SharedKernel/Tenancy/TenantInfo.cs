namespace Orak.SharedKernel.Tenancy;

/// <param name="ThemeId">Null until site settings hold a theme (F-CNT-01).</param>
public sealed record TenantInfo(Guid Id, string Slug, string Name, Vertical Vertical, TenantStatus Status, string? ThemeId);
