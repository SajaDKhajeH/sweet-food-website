using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>A browser in which a buyer is signed in. It ends with its row.</summary>
internal sealed class BuyerSession : Entity, ITenantOwned
{
    private BuyerSession()
    {
    }

    public BuyerSession(Guid buyerId, string tokenHash, DateTimeOffset expiresAt)
    {
        BuyerId = buyerId;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
    }

    public Guid TenantId { get; private set; }

    public Guid BuyerId { get; private set; }

    /// <summary>Of the secret in the cookie, which is not stored: a copy of the database opens no account.</summary>
    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }
}
