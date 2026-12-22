using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Domain;
using Orak.Persistence;

namespace Orak.Modules.Content.Services;

/// <summary>Keeps old addresses of the current tenant alive (SEO-PWA.md §1.4). Paths are decoded.</summary>
public sealed class Redirects(OrakDbContext db) : IMovedPageReader
{
    /// <summary>
    /// Stages the move of a page in the current unit of work. What led to the old address leads to the new one
    /// afterwards, so that there is never more than one step and no circle.
    /// </summary>
    public async Task AddMoveAsync(string from, string to, CancellationToken ct)
    {
        var known = await db.Set<Redirect>()
            .Where(r => r.FromPath == from || r.FromPath == to || r.ToPath == from).ToListAsync(ct);

        // The new address has a page again.
        var obsolete = known.Where(r => r.FromPath == to).ToList();
        db.RemoveRange(obsolete);
        foreach (var redirect in known.Except(obsolete))
        {
            redirect.LeadTo(to);
        }

        if (known.TrueForAll(r => r.FromPath != from))
        {
            db.Add(Redirect.Between(from, to));
        }
    }

    /// <inheritdoc />
    public async Task<string?> FindAsync(string path, CancellationToken ct)
    {
        var to = path.Length > Redirect.PathMaxLength
            ? null
            : await db.Set<Redirect>().Where(r => r.FromPath == path).Select(r => r.ToPath).SingleOrDefaultAsync(ct);

        // The database sees some spellings as equal.
        return to == path ? null : to;
    }
}
