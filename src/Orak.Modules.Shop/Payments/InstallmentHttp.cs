using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Orak.Modules.Shop.Payments;

/// <summary>
/// How the adapters of SnappPay and Digipay talk to them: JSON after a sign-in with the password of the shop. Each sign-in is
/// for one payment; there are too few of them to keep a token.
/// </summary>
/// <param name="http">From <see cref="CreateClient"/>.</param>
/// <param name="gateway">For the log.</param>
/// <param name="logger">Never gets what is sent or answered, only codes.</param>
/// <param name="headers">Sent with everything, when the gateway wants headers of its own.</param>
internal sealed class InstallmentHttp(
    HttpClient http, string gateway, ILogger logger, IReadOnlyDictionary<string, string>? headers = null)
{
    public static HttpClient CreateClient(HttpMessageHandler handler) => new(handler) { Timeout = TimeSpan.FromSeconds(20) };

    /// <returns>Null when the gateway did not let us in or did not answer.</returns>
    public async Task<AuthenticationHeaderValue?> SignInAsync(
        Uri address, InstallmentCredentials credentials, HttpContent form, CancellationToken ct)
    {
        var answer = await SendAsync("sign-in", HttpMethod.Post, address, credentials.Basic, form, ct);
        if (answer is null)
        {
            return null;
        }

        if (Text(answer.Value, "access_token") is { Length: > 0 } token && token.All(c => c is > ' ' and <= '~'))
        {
            return new AuthenticationHeaderValue("Bearer", token);
        }

        // The codes of the shop are wrong or blocked, or the address of this server is not registered.
        logger.LogError("{Gateway} refused the sign-in of a shop", gateway);
        return null;
    }

    public Task<JsonElement?> PostAsync(string what, Uri address, AuthenticationHeaderValue token, object body, CancellationToken ct) =>
        SendAsync(what, HttpMethod.Post, address, token, JsonContent.Create(body), ct);

    public Task<JsonElement?> GetAsync(string what, Uri address, AuthenticationHeaderValue token, CancellationToken ct) =>
        SendAsync(what, HttpMethod.Get, address, token, null, ct);

    public static JsonElement? Part(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : null;

    public static string? Text(JsonElement? element, string name) =>
        element is { } parent && Part(parent, name) is { } value
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null,
            }
            : null;

    public static int? Number(JsonElement? element, string name) =>
        int.TryParse(Text(element, name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <returns>Where the buyer pays; null for anything but a secure address.</returns>
    public static Uri? PaymentPage(JsonElement? element, string name) =>
        Uri.TryCreate(Text(element, name), UriKind.Absolute, out var page) && page.Scheme == Uri.UriSchemeHttps ? page : null;

    /// <returns>A JSON object with any status; null without a readable answer.</returns>
    private async Task<JsonElement?> SendAsync(
        string what, HttpMethod method, Uri address, AuthenticationHeaderValue authorization, HttpContent? content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, address) { Content = content };
        request.Headers.Authorization = authorization;
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        foreach (var (name, value) in headers ?? new Dictionary<string, string>())
        {
            request.Headers.Add(name, value);
        }

        try
        {
            using var response = await http.SendAsync(request, ct);
            var answer = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (answer.ValueKind == JsonValueKind.Object)
            {
                return answer;
            }

            logger.LogWarning("{Gateway} answered {What} with status {Status} and nothing readable", gateway, what, (int)response.StatusCode);
        }
        catch (HttpRequestException e)
        {
            logger.LogWarning("{Gateway} was not reached for {What}: {Reason}", gateway, what, e.HttpRequestError);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            logger.LogWarning("{Gateway} answered {What} with something else than JSON", gateway, what);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("{Gateway} did not answer {What} in time", gateway, what);
        }

        return null;
    }
}
