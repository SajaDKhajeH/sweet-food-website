namespace Orak.SharedKernel.Caching;

/// <summary>What of a tenant is out of date. Stored in the database.</summary>
public static class CacheTags
{
    /// <summary>Its pages.</summary>
    public const string Pages = "pages";

    /// <summary>Its pages, its addresses and its status.</summary>
    public const string Domains = "domains";
}
