using System.Security.Cryptography;
using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>
/// Lets one customer see chosen films for a while (ADR-0023). Its address alone opens nothing: a code goes to
/// <see cref="Mobile"/> first, and that number stands over the films.
/// </summary>
internal sealed class ViewingLink : Entity, ITenantOwned
{
    public const int TokenLength = 32;

    private readonly List<ViewingLinkFilm> _films = [];

    private ViewingLink()
    {
    }

    public ViewingLink(Guid requestId, string mobile, string? message, DateTimeOffset expiresAt, IEnumerable<Guid> filmIds)
    {
        RequestId = requestId;
        Token = RandomNumberGenerator.GetHexString(TokenLength, lowercase: true);
        Mobile = mobile;
        Message = message;
        ExpiresAt = expiresAt;
        _films.AddRange(filmIds.Select((film, index) => new ViewingLinkFilm(film, index + 1)));
    }

    public Guid TenantId { get; private set; }

    public Guid RequestId { get; private set; }

    /// <summary>The secret in the address.</summary>
    public string Token { get; private set; } = string.Empty;

    /// <summary>Canonical; of the customer when the link was made.</summary>
    public string Mobile { get; private set; } = string.Empty;

    /// <summary>What the studio says to the customer above the films.</summary>
    public string? Message { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>How often the code was entered, which is about how many browsers have it open.</summary>
    public int OpenCount { get; private set; }

    public DateTimeOffset? FirstOpenedAt { get; private set; }

    public DateTimeOffset? LastOpenedAt { get; private set; }

    public IReadOnlyCollection<ViewingLinkFilm> Films => _films;

    internal void ExtendTo(DateTimeOffset expiresAt) => ExpiresAt = expiresAt;

    internal void Revoke(DateTimeOffset now) => RevokedAt = now;
}
