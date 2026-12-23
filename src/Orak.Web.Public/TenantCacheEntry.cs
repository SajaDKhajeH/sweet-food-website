using System.ComponentModel;

namespace Orak.Web.Public;

/// <param name="ReadAt">When the reading of it began.</param>
/// <param name="Value">What was read. Nobody changes it, so the memory can hand out the same one again and again.</param>
[ImmutableObject(true)]
internal sealed record TenantCacheEntry<T>(DateTimeOffset ReadAt, T Value);
