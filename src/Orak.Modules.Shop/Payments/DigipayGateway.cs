using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Orak.Modules.Shop.Payments;

/// <summary>
/// Digipay, unified gateway (UPG): the buyer chooses there between instalments, credit, wallet and card. A payment can be
/// asked about only with the tracking code the buyer brings back; one that is never verified goes back to the buyer.
/// </summary>
/// <param name="http">From <see cref="InstallmentHttp.CreateClient"/>.</param>
/// <param name="isSandbox">Their test side, where no money moves.</param>
/// <param name="logger">Never gets the credentials.</param>
internal sealed class DigipayGateway(HttpClient http, bool isSandbox, ILogger<DigipayGateway> logger) : IPaymentGateway
{
    private const int Done = 0;
    private const int NotFound = 9000;
    private const int Expired = 9003;
    private const int NotCompleted = 9007;

    /// <summary>Asks for the page with every way to pay; what was chosen comes back with the buyer.</summary>
    private const int AnyType = 11;

    private const int Credit = 5;
    private const int Instalments = 13;

    /// <summary>Goods that last, in their list of kinds.</summary>
    private const int DurableGoods = 1;

    /// <summary>The way we ask, and the version of their interface that is spoken here.</summary>
    private static readonly Dictionary<string, string> Headers = new() { ["Agent"] = "WEB", ["Digipay-Version"] = "2022-02-02" };

    private static readonly int[] Types = [0, Credit, AnyType, Instalments, 24];

    private readonly InstallmentHttp _api = new(http, nameof(OnlinePaymentMethod.Digipay), logger, Headers);

    private readonly Uri _host = new(isSandbox ? "https://uat.mydigipay.info/digipay/api/" : "https://api.mydigipay.com/digipay/api/");

    public OnlinePaymentMethod Method => OnlinePaymentMethod.Digipay;

    /// <summary>Of its own for the test side, so that its payments are never asked about at the real one.</summary>
    public string Name => isSandbox ? "DigipaySandbox" : "Digipay";

    public string? ReferenceParameter => null;

    public bool NeedsPurchase => true;

    public async Task<PaymentStart?> StartAsync(PaymentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Purchase is not { } purchase
            || InstallmentCredentials.Read(request.Credentials) is not { } known
            || await SignInAsync(known, ct) is not { } session)
        {
            return null;
        }

        var answer = await _api.PostAsync(
            "ticket",
            new Uri(_host, $"tickets/business?type={AnyType}"),
            session,
            new
            {
                amount = decimal.ToInt64(request.AmountRial),
                cellNumber = purchase.Mobile,
                providerId = purchase.Attempt,
                callbackUrl = $"{request.ReturnUrl.AbsoluteUri}/{purchase.Attempt}",
                basketDetailsDto = new
                {
                    basketId = purchase.Attempt,
                    items = purchase.Items.Select(i => new
                    {
                        // The shop sells its own goods.
                        sellerId = known.UserName,
                        supplierId = known.UserName,
                        productCode = i.Id,
                        brand = i.Category,
                        productType = DurableGoods,
                        count = i.Count,
                        categoryId = i.Category,
                    }),
                },
            },
            ct);
        if (CodeOf(answer) is Done && InstallmentHttp.PaymentPage(answer, "redirectUrl") is { } page)
        {
            return new PaymentStart(purchase.Attempt, page);
        }

        if (answer is not null)
        {
            logger.LogWarning("Digipay refused a payment with code {Code}", CodeOf(answer));
        }

        return null;
    }

    /// <returns>Type and tracking code, as <c>13:123456</c>; both are asked for again later.</returns>
    public string? ReadReturn(string reference, Func<string, string?> field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return string.Equals(field("result"), "SUCCESS", StringComparison.OrdinalIgnoreCase)
            && string.Equals(field("providerId") ?? reference, reference, StringComparison.OrdinalIgnoreCase)
            && Read($"{field("type")}:{field("trackingCode")}") is { } known
                ? $"{known.Type}:{known.TrackingCode}"
                : null;
    }

    public async Task<PaymentVerification> VerifyAsync(PaymentQuestion question, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (Read(question.ReturnData) is not { } known)
        {
            // Without a tracking code nobody can be asked, and without the question no money is taken.
            return new PaymentVerification(PaymentOutcome.NotPaid);
        }

        if (InstallmentCredentials.Read(question.Credentials) is not { } credentials || await SignInAsync(credentials, ct) is not { } session)
        {
            return new PaymentVerification(PaymentOutcome.Unknown);
        }

        var answer = await _api.PostAsync(
            "verify",
            new Uri(_host, $"purchases/verify?type={known.Type}"),
            session,
            new { trackingCode = known.TrackingCode, providerId = question.Reference },
            ct);
        switch (CodeOf(answer))
        {
            case Done when !string.Equals(InstallmentHttp.Text(answer, "providerId"), question.Reference, StringComparison.OrdinalIgnoreCase):
                // The tracking code of another purchase, which the buyer can write into the return.
                logger.LogError("Digipay verified another purchase than the one that was asked about");
                return new PaymentVerification(PaymentOutcome.NotPaid);
            case Done when InstallmentHttp.Text(answer, "amount") != decimal.ToInt64(question.AmountRial).ToString(CultureInfo.InvariantCulture):
                logger.LogError("Digipay verified a payment with another amount");
                break;
            case Done:
                return new PaymentVerification(PaymentOutcome.Succeeded, known.TrackingCode);
            case NotFound or Expired or NotCompleted:
                return new PaymentVerification(PaymentOutcome.NotPaid);
            case { } code:
                logger.LogError("Digipay did not say whether a payment was made: code {Code}", code);
                break;
        }

        return new PaymentVerification(PaymentOutcome.Unknown);
    }

    /// <summary>They pay the shop for a purchase on credit only after its goods arrived.</summary>
    public bool WantsDeliveryReport(string? returnData) => Read(returnData) is { Type: Credit or Instalments };

    public async Task<bool> ReportDeliveryAsync(DeliveryReport report, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (Read(report.ReturnData) is not { } known
            || InstallmentCredentials.Read(report.Credentials) is not { } credentials
            || await SignInAsync(credentials, ct) is not { } session)
        {
            return false;
        }

        var answer = await _api.PostAsync(
            "deliver",
            new Uri(_host, $"purchases/deliver?type={known.Type}"),
            session,
            new
            {
                deliveryDate = report.At.ToUnixTimeMilliseconds(),
                invoiceNumber = report.OrderCode,
                trackingCode = known.TrackingCode,
                products = report.Products,
            },
            ct);
        if (CodeOf(answer) is Done)
        {
            return true;
        }

        logger.LogError("Digipay did not accept that goods arrived: code {Code}", CodeOf(answer));
        return false;
    }

    private static int? CodeOf(JsonElement? answer) =>
        answer is { } content ? InstallmentHttp.Number(InstallmentHttp.Part(content, "result"), "status") : null;

    private static Purchase? Read(string? returnData)
    {
        var parts = returnData?.Split(':', 2);
        return parts is [var type, { Length: > 0 and <= 100 } code]
            && int.TryParse(type, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && Types.Contains(number)
            && code.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
                ? new Purchase(number, code)
                : null;
    }

    private async Task<AuthenticationHeaderValue?> SignInAsync(InstallmentCredentials credentials, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent(credentials.UserName), "username" },
            { new StringContent(credentials.Password), "password" },
            { new StringContent("password"), "grant_type" },
        };
        return await _api.SignInAsync(new Uri(_host, "oauth/token"), credentials, form, ct);
    }

    private sealed record Purchase(int Type, string TrackingCode);
}
