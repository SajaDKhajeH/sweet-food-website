namespace Orak.Modules.Platform.Services;

/// <param name="TenantSlug">Exactly; empty for every tenant and for what belongs to none, such as logins.</param>
/// <param name="UserId">Who did it, or the account it was done to.</param>
/// <param name="Action">Exactly, such as <c>Tenant.Created</c>.</param>
/// <param name="Period">When it happened.</param>
public sealed record AuditFilter(
    string? TenantSlug = null, Guid? UserId = null, string? Action = null, AuditPeriod Period = AuditPeriod.All);
