using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Forms.Sms;

/// <summary>
/// Kavenegar's template call, <c>verify/lookup</c> (ADR-0017). The API key is a part of the address, so the address must
/// never be logged: the client is not made by the factory of the framework, which logs addresses.
/// </summary>
internal sealed class KavenegarSmsSender(HttpClient http, IOptions<SmsOptions> options, ILogger<KavenegarSmsSender> logger) : ISmsSender
{
    private static readonly Uri Host = new("https://api.kavenegar.com/");

    private const int Accepted = 200;

    // More words than that are refused by the provider.
    private const int MaxNameWords = 5;

    private static readonly Error NotSent = new Error("sms.not_sent", "Sms.Error.NotSent");

    /// <summary>Without a retry: the outbox tries again.</summary>
    public static HttpClient CreateClient(HttpMessageHandler handler) => new(handler) { Timeout = TimeSpan.FromSeconds(10) };

    public async Task<Result> SendAsync(SmsMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        var values = new Dictionary<string, string>
        {
            ["receptor"] = message.To,
            ["template"] = message.Template,
            ["token"] = WithoutSpaces(message.Code),
        };
        if (message.Value is not null)
        {
            values["token2"] = WithoutSpaces(message.Value);
        }

        if (message.Name is not null)
        {
            values["token10"] = string.Join(' ', Words(message.Name).Take(MaxNameWords));
        }

        try
        {
            using var content = new FormUrlEncodedContent(values);
            using var response = await http.PostAsync(
                new Uri(Host, $"v1/{Uri.EscapeDataString(options.Value.ApiKey!)}/verify/lookup.json"), content, ct);
            var status = await ReadStatusAsync(response, ct);
            if (status == Accepted)
            {
                return Result.Success();
            }

            logger.LogWarning("Kavenegar refused template {Template} with status {Status}", message.Template, status);
        }
        catch (HttpRequestException e)
        {
            logger.LogWarning("Kavenegar was not reached: {Reason}", e.HttpRequestError);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Kavenegar did not answer in time");
        }

        return Result.Failure(NotSent);
    }

    /// <summary>The body has the status of the call; without a readable one, that of HTTP.</summary>
    private static async Task<int> ReadStatusAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            return body.GetProperty("return").GetProperty("status").GetInt32();
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            // A page of something in between, which may well say 200.
            return response.IsSuccessStatusCode ? 0 : (int)response.StatusCode;
        }
    }

    private static string[] Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static string WithoutSpaces(string text) => string.Concat(Words(text));
}
