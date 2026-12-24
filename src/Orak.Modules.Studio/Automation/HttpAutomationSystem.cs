using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Studio.Automation;

/// <summary>
/// <c>POST api/site/leads</c> and <c>GET api/site/booking-address</c> below <c>Studio:AutomationAddress</c> (STUDIO.md §6).
/// The body of the first holds personal data and is never logged.
/// </summary>
internal sealed class HttpAutomationSystem(HttpClient http, IOptions<StudioOptions> options, ILogger<HttpAutomationSystem> logger) : IAutomationSystem
{
    private const string LeadsPath = "api/site/leads";
    private const string BookingPath = "api/site/booking-address";

    /// <summary>Without a retry or a redirect: the next run tries again, and the key goes nowhere else.</summary>
    public static HttpClient CreateClient(HttpMessageHandler handler) => new(handler) { Timeout = TimeSpan.FromSeconds(10) };

    public async Task<AutomationAnswer> SendAsync(string key, AutomationLead lead, CancellationToken ct)
    {
        try
        {
            using var message = Message(HttpMethod.Post, LeadsPath, key);
            message.Headers.TryAddWithoutValidation("Idempotency-Key", lead.Id.ToString("D"));
            message.Content = JsonContent.Create(lead, options: JsonSerializerOptions.Web);
            using var response = await http.SendAsync(message, ct);
            if (response.IsSuccessStatusCode)
            {
                return new AutomationAnswer(IsTaken: true, await ReferenceAsync(response, ct));
            }

            logger.LogWarning("The automation system refused request {RequestId} with status {Status}", lead.Id, (int)response.StatusCode);
        }
        catch (Exception e) when ((e is HttpRequestException or TaskCanceledException) && !ct.IsCancellationRequested)
        {
            logger.LogWarning("The automation system did not answer about request {RequestId}: {Problem}", lead.Id, e.GetType().Name);
        }

        return new AutomationAnswer(IsTaken: false);
    }

    public async Task<BookingAnswer> GetBookingAsync(string key, CancellationToken ct)
    {
        try
        {
            using var message = Message(HttpMethod.Get, BookingPath, key);
            using var response = await http.SendAsync(message, ct);
            if (response.StatusCode == HttpStatusCode.OK
                && await response.Content.ReadFromJsonAsync<JsonElement>(ct) is { ValueKind: JsonValueKind.Object } body
                && body.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
                && data.TryGetProperty("url", out var url))
            {
                if (url.ValueKind == JsonValueKind.Null)
                {
                    return new BookingAnswer(IsKnown: true);
                }

                if (url.ValueKind == JsonValueKind.String && url.GetString() is { Length: <= StudioText.AddressMaxLength } address && WebAddress.IsHttps(address))
                {
                    return new BookingAnswer(IsKnown: true, address);
                }
            }

            logger.LogWarning("The automation system did not say where appointments are booked: status {Status}", (int)response.StatusCode);
        }
        catch (Exception e) when ((e is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException or InvalidOperationException)
            && !ct.IsCancellationRequested)
        {
            logger.LogWarning("The automation system did not say where appointments are booked: {Problem}", e.GetType().Name);
        }

        return new BookingAnswer(IsKnown: false);
    }

    private HttpRequestMessage Message(HttpMethod method, string path, string key)
    {
        var message = new HttpRequestMessage(method, new Uri(new Uri(options.Value.AutomationAddress!), path));
        message.Headers.TryAddWithoutValidation("x-api-key", key);
        return message;
    }

    /// <summary>An answer without one is fine: it has the request.</summary>
    private static async Task<string?> ReferenceAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var value = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object ? data : body;
            return value.ValueKind == JsonValueKind.Object && value.TryGetProperty("id", out var id) && id.ToString() is { Length: > 0 and <= StudioText.ShortMaxLength } text
                ? text
                : null;
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }
}
