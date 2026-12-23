using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Services;

/// <summary>Who is signed in on the site of the shop (ADR-0019). Has nothing to do with the sessions of the CMS.</summary>
public sealed class BuyerSessions(OrakDbContext db, TimeProvider clock)
{
    /// <summary>Counted from the sign-in, however often the buyer comes back.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);

    internal const int TokenHashLength = 64;

    private const int TokenLength = 64;

    /// <param name="token">Of the cookie, which anybody can write.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<SignedInBuyer?> FindAsync(string? token, CancellationToken ct)
    {
        if (token?.Length != TokenLength)
        {
            return null;
        }

        var (hash, now) = (Hash(token), clock.GetUtcNow());
        var buyer = await db.Set<BuyerSession>()
            .Where(s => s.TokenHash == hash && s.ExpiresAt > now)
            .Join(db.Set<Buyer>(), s => s.BuyerId, b => b.Id, (s, b) => new { b.Id, b.Mobile })
            .SingleOrDefaultAsync(ct);
        return buyer is null ? null : new SignedInBuyer(buyer.Id, buyer.Mobile);
    }

    public async Task EndAsync(string? token, CancellationToken ct)
    {
        var hash = Hash(token ?? string.Empty);
        await db.Set<BuyerSession>().Where(s => s.TokenHash == hash).ExecuteDeleteAsync(ct);
    }

    /// <returns>The secret for the cookie.</returns>
    internal async Task<string> StartAsync(Guid buyerId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.Set<BuyerSession>().Where(s => s.BuyerId == buyerId && s.ExpiresAt <= now).ExecuteDeleteAsync(ct);

        var token = RandomNumberGenerator.GetHexString(TokenLength, lowercase: true);
        db.Add(new BuyerSession(buyerId, Hash(token), now + Lifetime));
        await db.SaveChangesAsync(ct);
        return token;
    }

    // Without a salt: the token itself is random.
    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
