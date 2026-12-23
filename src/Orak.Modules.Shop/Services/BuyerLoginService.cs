using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Content.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Signs a buyer in with a code sent to the mobile number (ADR-0019, SECURITY.md §2a). The first time makes the account,
/// so every number gets the same answer.
/// </summary>
public sealed class BuyerLoginService(
    OrakDbContext db,
    BuyerLoginFlows flows,
    BuyerSessions sessions,
    LoginCodeDelivery delivery,
    ISmsSender sms,
    IOwnerContactReader contacts,
    ITenantContext tenantContext,
    IClientIpHashProvider clientIp,
    TimeProvider clock,
    ILogger<BuyerLoginService> logger)
{
    /// <summary>Its text is in SHOP.md §10.</summary>
    public const string Template = "orak-login-code";

    public const int MobileInputMaxLength = 32;

    /// <param name="mobile">Any accepted spelling of the number.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The secret that stands for this sign-in until the code is entered.</returns>
    public async Task<Result<string>> StartAsync(string? mobile, CancellationToken ct)
    {
        if (mobile is null || mobile.Length > MobileInputMaxLength || !MobileNumber.TryNormalize(mobile, out var number))
        {
            return Result.Failure<string>(ShopErrors.CheckoutMobileInvalid);
        }

        var flow = flows.Open(tenantContext.TenantId!.Value, number);
        var sent = await SendAsync(flow, ct);
        if (!sent.IsSuccess)
        {
            return Result.Failure<string>(sent.Error!);
        }

        flows.Keep(flow);
        return Result.Success(flow.Id);
    }

    /// <summary>Another code for the same number; the earlier one no longer works.</summary>
    public async Task<Result> ResendAsync(string? id, CancellationToken ct) =>
        Find(id) is { } flow ? await SendAsync(flow, ct) : Result.Failure(ShopErrors.LoginOver);

    /// <returns>Null when the sign-in has to be started again.</returns>
    public BuyerLoginState? Describe(string? id) => Find(id)?.Describe(clock.GetUtcNow());

    /// <param name="id">What <see cref="StartAsync"/> returned.</param>
    /// <param name="code">As typed.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The secret of the new session.</returns>
    public async Task<Result<string>> EnterCodeAsync(string? id, string? code, CancellationToken ct)
    {
        if (Find(id) is not { } flow)
        {
            return Result.Failure<string>(ShopErrors.LoginOver);
        }

        if (!flow.TryPass(code, clock.GetUtcNow()))
        {
            logger.LogWarning("Login code of a buyer refused");
            return Result.Failure<string>(ShopErrors.LoginCodeInvalid);
        }

        var buyerId = await FindOrAddBuyerAsync(flow.Mobile, ct);
        var token = await sessions.StartAsync(buyerId, flow.IsCodeShown, ct);
        logger.LogInformation("Buyer {BuyerId} signed in", buyerId);
        return Result.Success(token);
    }

    private BuyerLoginFlow? Find(string? id) => flows.Find(id, tenantContext.TenantId!.Value);

    // Within the request: everybody gets a code, so the time it takes tells nothing, and a failure can be shown. Not
    // through the outbox, which would store the code (ADR-0013).
    private async Task<Result> SendAsync(BuyerLoginFlow flow, CancellationToken ct)
    {
        if (!await delivery.WorksAsync(ct))
        {
            return Result.Failure(ShopErrors.LoginNotSent);
        }

        // A code on the page costs nothing and hides nothing, and a demonstration signs in again and again.
        var isShown = await delivery.IsShownAsync(ct);
        if (!isShown && !flows.TryCountSend(flow.TenantId, flow.Mobile, clientIp.GetIpHash()))
        {
            logger.LogWarning("Login code of a buyer refused: too many requests");
            return Result.Failure(ShopErrors.LoginTooOften);
        }

        var code = flow.NewCode(clock.GetUtcNow(), isShown);
        if (isShown)
        {
            return Result.Success();
        }

        var business = (await contacts.FindAsync(ct))?.BusinessName ?? tenantContext.Tenant!.Name;
        if ((await sms.SendAsync(new SmsMessage(flow.Mobile, Template, code, Name: business), ct)).IsSuccess)
        {
            return Result.Success();
        }

        logger.LogError("Login code of a buyer not sent");
        return Result.Failure(ShopErrors.LoginNotSent);
    }

    private async Task<Guid> FindOrAddBuyerAsync(string mobile, CancellationToken ct)
    {
        Task<Guid?> Find() => db.Set<Buyer>().Where(b => b.Mobile == mobile).Select(b => (Guid?)b.Id).SingleOrDefaultAsync(ct);
        if (await Find() is { } known)
        {
            return known;
        }

        var buyer = new Buyer(mobile);
        db.Add(buyer);

        // Whoever has bought here before does not type it all again.
        var last = await db.Set<Order>().AsNoTracking()
            .Where(o => o.Mobile == mobile && o.PaidAt != null)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .FirstOrDefaultAsync(ct);
        if (last is not null)
        {
            var recipient = new OrderRecipient(
                last.FullName, last.Mobile, last.Province, last.City, last.Address, last.PostalCode, Note: null);
            db.Add(new BuyerAddress(buyer.Id, recipient, last.CreatedAt));
        }

        try
        {
            await db.SaveChangesAsync(ct);
            return buyer.Id;
        }
        catch (DbUpdateException)
        {
            // The same form, sent twice at once.
            db.ChangeTracker.Clear();
            if (await Find() is { } same)
            {
                return same;
            }

            throw;
        }
    }
}
