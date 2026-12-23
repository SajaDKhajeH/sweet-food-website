using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// Looks the account up and sends it the code, apart from the request: neither the answer nor the time it takes may
/// tell whether the number has an account. Not through the outbox, because it would store the code (ADR-0013).
/// </summary>
public sealed class PasswordResetSender(IServiceScopeFactory scopes, ISmsSender sms, ILogger<PasswordResetSender> logger)
{
    /// <summary>Registered in the Kavenegar panel; its text is in SECURITY.md §2.</summary>
    internal const string Template = "orak-reset-code";

    /// <summary>Returns at once.</summary>
    internal void Send(PasswordResetFlow flow, string code) => _ = Task.Run(() => SendAsync(flow, code));

    private async Task SendAsync(PasswordResetFlow flow, string code)
    {
        try
        {
            if (await FindAccountAsync(flow.Mobile) is not { } user)
            {
                return;
            }

            flow.BelongsTo(user.Id, user.SecurityStamp);
            var sent = await sms.SendAsync(new SmsMessage(flow.Mobile, Template, code), CancellationToken.None);
            if (sent.IsSuccess)
            {
                logger.LogInformation("Password reset code sent to user {UserId}", user.Id);
            }
            else
            {
                logger.LogError("Password reset code not sent to user {UserId}", user.Id);
            }
        }
#pragma warning disable CA1031 // Nobody awaits this: what is not caught here is never seen.
        catch (Exception e)
#pragma warning restore CA1031
        {
            logger.LogError(e, "Password reset code not sent");
        }
    }

    // Only an account that could also sign in, and never a SuperAdmin: a SIM card must not open every tenant. They get a
    // new password on the server (OperatorPasswordReset). Everybody else belongs to a tenant.
    private async Task<ApplicationUser?> FindAccountAsync(string mobile)
    {
        await using var scope = scopes.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Set<ApplicationUser>()
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.UserName == mobile && u.IsActive && u.TenantId != null);
        if (user is null)
        {
            return null;
        }

        return await AccountTenant.IsOpenAsync(user, scope.ServiceProvider.GetRequiredService<ITenantDirectory>(), CancellationToken.None)
            ? user
            : null;
    }
}
