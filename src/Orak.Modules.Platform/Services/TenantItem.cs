using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

public sealed record TenantItem(
    Guid Id, string Name, string PrimaryHost, Vertical Vertical, TenantStatus Status, DateTimeOffset CreatedAt);
