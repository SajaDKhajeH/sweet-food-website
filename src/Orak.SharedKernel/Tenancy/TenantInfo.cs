namespace Orak.SharedKernel.Tenancy;

public sealed record TenantInfo(Guid Id, string Slug, Vertical Vertical, TenantStatus Status, string ThemeId);
