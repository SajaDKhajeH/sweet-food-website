using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>Where the public site of the current tenant is.</summary>
public sealed class SiteAddress(ITenantContext tenants)
{
    /// <returns>What comes after the path of a kind of page, as the services make it.</returns>
    public static string SlugOf(string? slug, string? name) => Slug.Normalize(string.IsNullOrWhiteSpace(slug) ? name : slug);

    /// <param name="path">On the site, with its slash at the beginning.</param>
    /// <returns>Null while the site has no address.</returns>
    public string? Of(string path) => tenants.Tenant?.PrimaryHost is { } host ? $"https://{host}{path}" : null;
}
