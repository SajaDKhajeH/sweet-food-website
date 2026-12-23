using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>
/// Somebody who proved to hold a mobile number, in one shop. Made by the first sign-in; not a user of the CMS (ADR-0019).
/// </summary>
internal sealed class Buyer : Entity, ITenantOwned
{
    private Buyer()
    {
    }

    public Buyer(string mobile) => Mobile = mobile;

    public Guid TenantId { get; private set; }

    /// <summary>Canonical; unique within the tenant.</summary>
    public string Mobile { get; private set; } = string.Empty;
}
