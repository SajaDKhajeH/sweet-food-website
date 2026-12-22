using Orak.SharedKernel.Tenancy;

namespace Orak.Persistence.Caching;

/// <summary>A row of the log that the public app reads to forget what has changed (ADR-0014).</summary>
public sealed class CacheInvalidation : ITenantOwned
{
    public const int TagMaxLength = 50;

    /// <summary>
    /// Given by the database when the row is written, not when it becomes visible: a lower one can appear after a higher.
    /// </summary>
    public long Id { get; private set; }

    public Guid TenantId { get; private set; }

    public string Tag { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    internal static CacheInvalidation Of(string tag, DateTimeOffset now) => new() { Tag = tag, CreatedAt = now };
}
