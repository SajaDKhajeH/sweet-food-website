namespace Orak.Modules.Shop.Services;

/// <param name="Jobs">Of one page.</param>
/// <param name="Counts">Of every queue, whichever is shown.</param>
public sealed record SewingPage(IReadOnlyList<SewingJob> Jobs, IReadOnlyDictionary<SewingQueue, int> Counts);
