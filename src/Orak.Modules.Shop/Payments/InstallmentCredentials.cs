using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Orak.Modules.Shop.Payments;

/// <summary>What SnappPay and Digipay give a shop: a client of their OAuth server and a user.</summary>
public sealed record InstallmentCredentials(string ClientId, string ClientSecret, string UserName, string Password)
{
    public string Write() => JsonSerializer.Serialize(this);

    /// <returns>Null for something else.</returns>
    public static InstallmentCredentials? Read(string credentials)
    {
        try
        {
            return JsonSerializer.Deserialize<InstallmentCredentials>(credentials);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal AuthenticationHeaderValue Basic =>
        new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ClientId}:{ClientSecret}")));

    /// <summary>The secrets stay out of logs.</summary>
    public override string ToString() => nameof(InstallmentCredentials);
}
