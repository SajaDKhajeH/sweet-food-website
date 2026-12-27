using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Orak.Modules.Shop.Payments;

/// <summary>
/// SnappPay, online API version 1: the buyer pays in instalments, the shop gets the whole amount from SnappPay. A payment
/// counts only when it is verified and then settled; one that is not settled goes back to the buyer after 30 minutes.
/// </summary>
/// <param name="http">From <see cref="InstallmentHttp.CreateClient"/>.</param>
/// <param name="host">With a slash at the end.</param>
/// <param name="isSandbox">Their test side, where no money moves.</param>
/// <param name="logger">Never gets the credentials.</param>
internal sealed class SnappPayGateway(HttpClient http, Uri host, bool isSandbox, ILogger<SnappPayGateway> logger) : IPaymentGateway
{
    public static readonly Uri RealHost = new("https://api.snapppay.ir/");

    /// <summary>What <see cref="ReadReturn"/> keeps: the buyer came back and did not say that it failed.</summary>
    internal const string Returned = "OK";

    /// <summary>Of their price list; one for all goods until a contract says otherwise.</summary>
    private const int CommissionType = 100;

    private readonly InstallmentHttp _api = new(http, nameof(OnlinePaymentMethod.SnappPay), logger);

    private enum Step
    {
        /// <summary>Not confirmed. Paid or not, the status is the same.</summary>
        Open,
        Verified,
        Settled,
        GivenBack,
    }

    public OnlinePaymentMethod Method => OnlinePaymentMethod.SnappPay;

    /// <summary>Of its own for the test side, so that its payments are never asked about at the real one.</summary>
    public string Name => isSandbox ? "SnappPaySandbox" : "SnappPay";

    public string? ReferenceParameter => null;

    public bool NeedsPurchase => true;

    public async Task<PaymentStart?> StartAsync(PaymentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Purchase is not { } purchase || await SignInAsync(request.Credentials, ct) is not { } session)
        {
            return null;
        }

        var goods = Rial(purchase.GoodsRial);
        var shipping = Rial(purchase.ShippingRial);
        var discount = Rial(purchase.DiscountRial);
        var amount = Rial(request.AmountRial);
        var answer = await _api.PostAsync(
            "token",
            At("payment/v1/token"),
            session,
            new
            {
                amount,
                cartList = new[]
                {
                    new
                    {
                        cartId = 1,
                        cartItems = purchase.Items.Select(i => new
                        {
                            id = i.Id,
                            name = i.Name,
                            category = i.Category,
                            count = i.Count,
                            amount = Rial(i.AmountRial),
                            commissionType = CommissionType,
                        }),
                        shippingAmount = shipping,
                        taxAmount = 0,
                        isShipmentIncluded = true,
                        isTaxIncluded = true,
                        totalAmount = goods + shipping,
                    },
                },
                discountAmount = discount,

                // With a deposit: the part of the order that is paid at another time.
                externalSourceAmount = goods + shipping - discount - amount,
                mobile = $"+98{purchase.Mobile[1..]}",
                paymentMethodTypeDto = "INSTALLMENT",
                returnURL = $"{request.ReturnUrl.AbsoluteUri}/{purchase.Attempt}",
                transactionId = purchase.Attempt,
            },
            ct);
        if (IsSuccess(answer, "token") is { } response
            && InstallmentHttp.Text(response, "paymentToken") is { Length: > 0 and <= PaymentStart.MaxTokenLength } token
            && InstallmentHttp.PaymentPage(response, "paymentPageUrl") is { } page)
        {
            return new PaymentStart(purchase.Attempt, page, token);
        }

        return null;
    }

    /// <remarks>
    /// They post <c>state</c>, <c>OK</c> or <c>FAILED</c>. The name is not the same in every description of the API, so only
    /// a clear no counts as one: asking about a payment that was not made does no harm.
    /// </remarks>
    public string? ReadReturn(string reference, Func<string, string?> field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var state = field("state") ?? field("status");
        return state?.ToUpperInvariant() is "FAILED" or "FAILURE" or "CANCEL" or "CANCELED" or "CANCELLED" ? null : Returned;
    }

    /// <remarks>
    /// Nothing is asked before the buyer came back: their steps begin with the return, and a buyer may still be paying. The
    /// amount is not compared, because it belongs to the token, which only we know.
    /// </remarks>
    public async Task<PaymentVerification> VerifyAsync(PaymentQuestion question, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (question.ReturnData is null)
        {
            return new PaymentVerification(PaymentOutcome.NotPaid);
        }

        if (question.Token is not { } token || await SignInAsync(question.Credentials, ct) is not { } session)
        {
            return new PaymentVerification(PaymentOutcome.Unknown);
        }

        // Where it stands first: an answer of the last time may have been lost, and no step is taken twice.
        var status = IsSuccess(
            await _api.GetAsync("status", At($"payment/v1/status?paymentToken={Uri.EscapeDataString(token)}"), session, ct), "status");
        if (status is null)
        {
            return new PaymentVerification(PaymentOutcome.Unknown);
        }

        var step = StepOf(InstallmentHttp.Text(status, "status"));
        if (step == Step.GivenBack)
        {
            return new PaymentVerification(PaymentOutcome.NotPaid);
        }

        // A refusal is not taken for "not paid": as long as nothing is settled the money goes back by itself, and then the
        // status says so.
        if ((step == Step.Open && !await DoAsync("verify")) || (step != Step.Settled && !await DoAsync("settle")))
        {
            return new PaymentVerification(PaymentOutcome.Unknown);
        }

        return new PaymentVerification(PaymentOutcome.Succeeded, question.Reference);

        async Task<bool> DoAsync(string action) =>
            IsSuccess(await _api.PostAsync(action, At($"payment/v1/{action}"), session, new { paymentToken = token }, ct), action) is not null;
    }

    private static long Rial(decimal amount) => decimal.ToInt64(amount);

    private static Step StepOf(string? status) => status?.ToUpperInvariant() switch
    {
        "SETTLE" or "SETTLED" => Step.Settled,
        "VERIFY" or "VERIFIED" => Step.Verified,
        "REVERT" or "REVERTED" or "CANCEL" or "CANCELED" or "CANCELLED" or "FAILED" or "EXPIRED" => Step.GivenBack,
        _ => Step.Open,
    };

    private Uri At(string path) => new(host, $"api/online/{path}");

    private async Task<System.Net.Http.Headers.AuthenticationHeaderValue?> SignInAsync(string credentials, CancellationToken ct)
    {
        if (InstallmentCredentials.Read(credentials) is not { } known)
        {
            return null;
        }

        return await _api.SignInAsync(
            At("v1/oauth/token"),
            known,
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["scope"] = "online-merchant",
                ["username"] = known.UserName,
                ["password"] = known.Password,
            }),
            ct);
    }

    /// <returns>The answer itself, out of its envelope; null when it is a refusal or none.</returns>
    private JsonElement? IsSuccess(JsonElement? answer, string what)
    {
        if (answer is not { } envelope)
        {
            return null;
        }

        if (InstallmentHttp.Part(envelope, "successful") is { ValueKind: JsonValueKind.True })
        {
            return InstallmentHttp.Part(envelope, "response") ?? envelope;
        }

        var error = InstallmentHttp.Part(envelope, "errorData") ?? InstallmentHttp.Part(envelope, "error");
        logger.LogWarning(
            "SnappPay refused {What} with code {Code}",
            what,
            InstallmentHttp.Number(error, "errorCode") ?? InstallmentHttp.Number(error, "code"));
        return null;
    }
}
