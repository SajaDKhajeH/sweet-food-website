namespace Orak.Modules.Platform.Services;

/// <param name="Hostname">The address.</param>
/// <param name="IsPrimary">The other addresses redirect to this one.</param>
/// <param name="IsActive">Whether it leads to the site.</param>
public sealed record TenantFileDomain(string Hostname, bool IsPrimary, bool IsActive);
