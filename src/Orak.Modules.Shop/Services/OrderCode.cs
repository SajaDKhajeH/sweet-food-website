using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Services;

internal static class OrderCode
{
    /// <summary>The details that tell a reader of the audit log which order it was, with nothing about the buyer.</summary>
    public static async Task<IReadOnlyDictionary<string, string>> ForAuditAsync(OrakDbContext db, Guid orderId, CancellationToken ct) =>
        new Dictionary<string, string>
        {
            ["code"] = await db.Set<Order>().Where(o => o.Id == orderId).Select(o => o.ReferenceCode).SingleAsync(ct),
        };
}
