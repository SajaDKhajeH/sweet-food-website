using Microsoft.Extensions.Options;
using Orak.Modules.Platform.Domain;
using Orak.SharedKernel.Configuration;

namespace Orak.Modules.Platform.Services;

/// <summary>
/// Knows which hosts belong to the platform itself, so that they never lead to a tenant whatever the database says
/// (ADR-0003, ADR-0004).
/// </summary>
internal sealed class PlatformHosts
{
    private readonly string _apex;
    private readonly string _cmsHost;

    public PlatformHosts(IOptions<PlatformOptions> options)
    {
        _apex = Normalize(options.Value.PlatformDomain, nameof(PlatformOptions.PlatformDomain));
        _cmsHost = Normalize(options.Value.CmsHost, nameof(PlatformOptions.CmsHost));
    }

    /// <summary>
    /// False for the platform domain, the CMS host, reserved labels and anything deeper than one label below the
    /// platform domain. True for a possible tenant address, which includes every host outside the platform domain.
    /// </summary>
    /// <param name="hostname">As <see cref="HostName.Normalize"/> spells it.</param>
    public bool CanLeadToTenant(string hostname)
    {
        if (hostname == _apex || hostname == _cmsHost)
        {
            return false;
        }

        // A slug has no dot, so its rules also refuse deeper names.
        return !IsOnPlatformDomain(hostname)
            || TenantSlug.Validate(hostname[..^(_apex.Length + 1)]).IsSuccess;
    }

    /// <summary>True for the platform domain and everything below it, where nobody brings a domain of their own.</summary>
    public bool IsOnPlatformDomain(string hostname) =>
        hostname == _apex || hostname.EndsWith("." + _apex, StringComparison.Ordinal);

    private static string Normalize(string host, string setting) =>
        HostName.Normalize(host) ?? throw new InvalidOperationException($"{setting} is not a host name of two or more labels.");
}
