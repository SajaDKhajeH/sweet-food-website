namespace Orak.Modules.Studio.Services;

public sealed record StudioRequestPage(IReadOnlyList<StudioRequestItem> Items, int TotalCount);
