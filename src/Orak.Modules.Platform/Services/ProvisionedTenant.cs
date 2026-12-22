namespace Orak.Modules.Platform.Services;

/// <param name="Hostname">The platform subdomain, where the site answers.</param>
/// <param name="TemporaryPassword">Of the owner. Stored nowhere: it can only be passed on now.</param>
public sealed record ProvisionedTenant(Guid Id, string Hostname, string TemporaryPassword);
