using System.Text.RegularExpressions;

namespace Orak.ArchitectureTests;

/// <summary>Text rules over source files. Each returns the offending file paths.</summary>
internal static partial class SourceRules
{
    // MULTITENANCY.md §4. Extending this list requires updating that table.
    private static readonly string[] FilterBypassAllowList =
    [
        "DomainResolver.cs",
        "PlatformTenantQueries.cs",
        "OutboxDispatcher.cs",
        "CacheInvalidationPoller.cs",
        "CacheInvalidationCleanupJob.cs",
        "SubscriptionStatusWorker.cs",
        "DomainVerificationWorker.cs",
        "MediaCleanupWorker.cs",
        "AuditLogReader.cs",
    ];

    public static IEnumerable<string> QueryFilterBypass(IEnumerable<SourceFile> files) =>
        Matching(files.Where(f => !FilterBypassAllowList.Contains(f.Name)), FilterBypass());

    public static IEnumerable<string> DirectClockAccess(IEnumerable<SourceFile> files) => Matching(files, Clock());

    public static IEnumerable<string> UnencodedMarkup(IEnumerable<SourceFile> files) =>
        Matching(files.Where(f => f.Name != "SafeHtml.cs"), RawMarkup());

    public static IEnumerable<string> RawSql(IEnumerable<SourceFile> files) => Matching(files, RawSqlCall());

    public static IEnumerable<string> BulkTenantReassignment(IEnumerable<SourceFile> files) => Matching(files, SetTenant());

    public static IEnumerable<string> PersianLiterals(IEnumerable<SourceFile> files) =>
        Matching(files.Where(f => !f.Path.EndsWith(".css", StringComparison.Ordinal)), ArabicScript());

    public static IEnumerable<string> PhysicalCssProperties(IEnumerable<SourceFile> files) =>
        Matching(files.Where(f => f.Path.EndsWith(".css", StringComparison.Ordinal)), PhysicalCss());

    private static IEnumerable<string> Matching(IEnumerable<SourceFile> files, Regex pattern) =>
        files.Where(f => pattern.IsMatch(f.Content)).Select(f => f.Path);

    [GeneratedRegex(@"\bIgnoreQueryFilters\b")]
    private static partial Regex FilterBypass();

    [GeneratedRegex(@"\bDateTime(Offset)?\s*\.\s*(UtcNow|Now|Today)\b")]
    private static partial Regex Clock();

    [GeneratedRegex(@"\bHtml\s*\.\s*Raw\b|\bMarkupString\b|\bHtmlString\b")]
    private static partial Regex RawMarkup();

    [GeneratedRegex(@"\b(FromSqlRaw|ExecuteSqlRaw(Async)?|SqlQueryRaw)\b")]
    private static partial Regex RawSqlCall();

    [GeneratedRegex(@"SetProperty\s*\([^;]*\bTenantId\b")]
    private static partial Regex SetTenant();

    [GeneratedRegex(@"[\u0600-\u06FF]")]
    private static partial Regex ArabicScript();

    [GeneratedRegex(@"(?<![\w-])((margin|padding|border)-(left|right)|left\s*:|right\s*:|(text-align|float|clear)\s*:\s*(left|right))")]
    private static partial Regex PhysicalCss();
}
