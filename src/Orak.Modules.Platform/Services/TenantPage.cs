namespace Orak.Modules.Platform.Services;

public sealed record TenantPage(IReadOnlyList<TenantItem> Items, int TotalCount);
