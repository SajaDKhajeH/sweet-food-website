namespace Orak.Modules.Platform.Services;

public sealed record AuditPage(IReadOnlyList<AuditItem> Items, int TotalCount);
