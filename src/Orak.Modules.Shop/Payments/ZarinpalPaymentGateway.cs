using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Orak.Modules.Shop.Payments;

/// <summary>
/// Zarinpal, API version 4. The credentials are the merchant id. Only the codes that are clear about the money count as
/// an answer; every other one is <see cref="PaymentOutcome.Unknown"/>.
/// </summary>
/// <param name="http">From <see cref="CreateClient"/>.</param>
/// <param name="isSandbox">Their test gateway, where no money moves.</param>
/// <param name="logger">Never gets the merchant id.</param>
internal sealed class ZarinpalPaymentGateway(HttpClient http, bool isSandbox, ILogger<ZarinpalPaymentGateway> logger) : IPaymentGateway
{
    private const int Accepted = 100;
    private const int VerifiedBefore = 101;
    private const int NotPaid = -51;

    private readonly Uri _host = new(isSandbox ? "https://sandbox.zarinpal.com/" : "https://payment.zarinpal.com/");

    /// <summary>Of its own for the test gateway, so that its payments are never asked about at the real one.</summary>
    public string Name => isSandbox ? "ZarinpalSandbox" : "Zarinpal";

    public OnlinePaymentMethod Method => OnlinePaymentMethod.Card;

    public string? ReferenceParameter => "Authority";

    public static HttpClient CreateClient(HttpMessageHandler handler) => new(handler) { Timeout = TimeSpan.FromSeconds(10) };

    public async Task<PaymentStart?> StartAsync(PaymentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var answer = await PostAsync(
            "request",
            new
            {
                merchant_id = request.Credentials,
                amount = WholeRial(request.AmountRial),

                // Said on every request: their default is not ours to rely on.
                currency = "IRR",
                description = request.OrderCode,
                callback_url = request.ReturnUrl.AbsoluteUri,
            },
            ct);
        if (answer is { Code: Accepted } && Text(answer.Data, "authority") is { Length: > 0 and <= PaymentStart.MaxReferenceLength } authority)
        {
            return new PaymentStart(authority, new Uri(_host, $"pg/StartPay/{Uri.EscapeDataString(authority)}"));
        }

        if (answer is not null)
        {
            // Nearly always something the operator has to put right: the merchant id, the domain or the account.
            logger.LogError("Zarinpal refused a payment with code {Code}", answer.Code);
        }

        return null;
    }

    /// <remarks>
    /// Their manual asks only after a return with <c>Status=OK</c>. We ask always: anybody can write that address, and a
    /// buyer who paid may never come back. For a payment that was not made the answer is <see cref="NotPaid"/>.
    /// </remarks>
    public async Task<PaymentVerification> VerifyAsync(PaymentQuestion question, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(question);
        var answer = await PostAsync(
            "verify",
            new { merchant_id = question.Credentials, amount = WholeRial(question.AmountRial), authority = question.Reference },
            ct);
        switch (answer?.Code)
        {
            case Accepted or VerifiedBefore:
                return new PaymentVerification(PaymentOutcome.Succeeded, BankReference(answer.Data));
            case NotPaid:
                return new PaymentVerification(PaymentOutcome.NotPaid);
            case { } code:
                logger.LogError("Zarinpal did not say whether a payment was made: code {Code}", code);
                break;
        }

        return new PaymentVerification(PaymentOutcome.Unknown);
    }

    private static long WholeRial(decimal amount) => decimal.ToInt64(amount);

    private static string? BankReference(JsonElement data) =>
        Text(data, "ref_id") is { Length: <= PaymentVerification.MaxBankReferenceLength } reference ? reference : null;

    /// <returns>Null without a readable answer.</returns>
    private async Task<Answer?> PostAsync(string method, object body, CancellationToken ct)
    {
        try
        {
            using var response = await http.PostAsJsonAsync(new Uri(_host, $"pg/v4/payment/{method}.json"), body, ct);
            var content = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (Read(content, "data") is { } data)
            {
                return data;
            }

            if (Read(content, "errors") is { } errors)
            {
                return errors;
            }

            logger.LogWarning("Zarinpal answered {Method} with status {Status} and no code", method, (int)response.StatusCode);
        }
        catch (HttpRequestException e)
        {
            logger.LogWarning("Zarinpal was not reached: {Reason}", e.HttpRequestError);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // A page of something in between, which may well say 200, or name a character set that does not exist.
            logger.LogWarning("Zarinpal answered {Method} with something else than JSON", method);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Zarinpal did not answer in time");
        }

        return null;
    }

    /// <summary>The part of the answer that has a code; the other one is an empty list.</summary>
    private static Answer? Read(JsonElement content, string part) =>
        content.ValueKind == JsonValueKind.Object
        && content.TryGetProperty(part, out var element)
        && int.TryParse(Text(element, "code"), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var code)
            ? new Answer(code, element)
            : null;

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null,
            }
            : null;

    private sealed record Answer(int Code, JsonElement Data);
}
