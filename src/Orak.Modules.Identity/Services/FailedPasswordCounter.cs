using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;

namespace Orak.Modules.Identity.Services;

/// <summary>Counts a wrong password towards the lockout of its account (SECURITY.md §2).</summary>
internal static class FailedPasswordCounter
{
    // A count is lost only to another write of the account, and the limit is reached after a few of those.
    private const int CountAttempts = IdentityModuleRegistration.MaxFailedAccessAttempts + 2;

    // Saves at once, so it comes before an audit entry is staged and outside any transaction that is rolled back.
    // Leaves the account as stored in every case: an out-of-date one would make a later save fail.
    public static async Task CountAsync(
        OrakDbContext db,
        UserManager<ApplicationUser> users,
        ApplicationUser user,
        ILogger logger,
        CancellationToken ct)
    {
        var entry = db.Entry(user);
        for (var attempt = 1; attempt <= CountAttempts; attempt++)
        {
            // An update that lost to another request's leaves the account modified and out of date.
            if (entry.State != EntityState.Unchanged)
            {
                await entry.ReloadAsync(ct);
                if (await users.IsLockedOutAsync(user))
                {
                    return;
                }
            }

            if ((await users.AccessFailedAsync(user)).Succeeded)
            {
                if (await users.IsLockedOutAsync(user))
                {
                    logger.LogWarning("Account locked for user {UserId}", user.Id);
                }

                return;
            }
        }

        await entry.ReloadAsync(ct);
        logger.LogWarning("Failed login not counted for user {UserId}", user.Id);
    }
}
