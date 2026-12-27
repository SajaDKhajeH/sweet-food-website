using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Text;

namespace Orak.Web.Common;

/// <summary>Binds DEPLOYMENT.md §3 settings and fails startup on anything invalid.</summary>
internal static class OrakOptionsRegistration
{
    public static void AddOrakOptions(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddOptions<PlatformOptions>()
            .Bind(configuration)
            .ValidateDataAnnotations()
            .Validate(
                o => IsHostName(o.PlatformDomain) && o.PlatformDomain.Contains('.', StringComparison.Ordinal),
                "PlatformDomain must be a host name of two or more labels, without scheme or port.")
            .Validate(
                o => IsHostName(o.CmsHost) && o.CmsHost.EndsWith("." + o.PlatformDomain, StringComparison.OrdinalIgnoreCase),
                "CmsHost must be a host name below PlatformDomain.")
            .Validate(o => o.TrustedProxies.All(IsIpAddress), "TrustedProxies must contain IP addresses only.")
            .Validate(o => o.PlatformPublicIps.All(IsIpAddress), "PlatformPublicIps must contain IP addresses only.")
            .ValidateOnStart();

        services.AddOptions<StorageOptions>().BindConfiguration(StorageOptions.Section)
            .PostConfigure(o =>
            {
                // Relative to the app, not to the directory the process was started in.
                if (!string.IsNullOrWhiteSpace(o.Root))
                {
                    o.Root = Path.GetFullPath(o.Root, builder.Environment.ContentRootPath);
                }
            })
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddOptions<SecurityOptions>().BindConfiguration(SecurityOptions.Section)
            .PostConfigure(o =>
            {
                if (string.IsNullOrEmpty(o.IpHashSalt) && builder.Environment.IsDevelopment())
                {
                    o.IpHashSalt = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                }
            })
            .ValidateDataAnnotations()
            .Validate(
                o => o.SuperAdminAddresses.All(a => IsIpAddress(a) || IPNetwork.TryParse(a, out _)),
                "Security:SuperAdminAddresses must contain IP addresses or CIDR ranges (such as 192.0.2.0/24) only.")
            .ValidateOnStart();

        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.Section)
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddOptions<SmsOptions>().BindConfiguration(SmsOptions.Section)
            .ValidateDataAnnotations()
            .Validate(
                o => o.Provider == SmsOptions.FakeProvider
                    || (o.Provider == SmsOptions.KavenegarProvider && !string.IsNullOrWhiteSpace(o.ApiKey)),
                "Sms:Provider must be 'Fake', or 'Kavenegar' with Sms:ApiKey.")
            .Validate(
                o => string.IsNullOrEmpty(o.FakeFile) || !builder.Environment.IsProduction(),
                "Sms:FakeFile cannot be set in Production: it holds codes that open accounts.")
            .ValidateOnStart();

        services.AddOptions<PaymentOptions>().BindConfiguration(PaymentOptions.Section)
            .ValidateDataAnnotations()
            .Validate(
                o => o.Provider is PaymentOptions.NoProvider or PaymentOptions.FakeProvider or PaymentOptions.ZarinpalProvider,
                "Payments:Provider must be 'None', 'Fake' or 'Zarinpal'.")
            .Validate(
                o => o.Provider != PaymentOptions.FakeProvider || !builder.Environment.IsProduction(),
                "Payments:Provider cannot be 'Fake' in Production: every order would be paid for nothing.")
            .Validate(
                o => !o.Sandbox || !builder.Environment.IsProduction(),
                "Payments:Sandbox cannot be true in Production: every order would be paid for nothing.")
            .Validate(
                o => o.SnappPaySandboxHost is not { } host
                    || (host.IsAbsoluteUri && host.Scheme == Uri.UriSchemeHttps && host.AbsoluteUri.EndsWith('/')),
                "Payments:SnappPaySandboxHost must be an https address that ends with a slash.")
            .ValidateOnStart();

        services.AddOptions<RateLimitOptions>().BindConfiguration(RateLimitOptions.Section)
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddOptions<MediaOptions>().BindConfiguration(MediaOptions.Section)
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddOptions<StudioOptions>().BindConfiguration(StudioOptions.Section)
            .ValidateDataAnnotations()
            .Validate(o => o.EmbedHosts.All(IsHostName), "Studio:EmbedHosts must contain host names only, without scheme or port.")
            .Validate(
                o => string.IsNullOrEmpty(o.AutomationAddress)
                    || (o.AutomationAddress.EndsWith('/') && WebAddress.IsHttps(o.AutomationAddress))
                    || (builder.Environment.IsDevelopment() && Uri.TryCreate(o.AutomationAddress, UriKind.Absolute, out _)),
                "Studio:AutomationAddress must be an https address that ends with a slash.")
            .PostConfigure(o => o.AutomationAddress = string.IsNullOrWhiteSpace(o.AutomationAddress) ? null : o.AutomationAddress)
            .ValidateOnStart();

        services.AddOptions<FeatureOptions>()
            .Configure(o =>
            {
                foreach (var item in configuration.GetSection(FeatureOptions.Section).GetChildren())
                {
                    o.Switches[item.Key] = bool.TryParse(item.Value, out var enabled)
                        ? enabled
                        : throw new OptionsValidationException(
                            nameof(FeatureOptions), typeof(FeatureOptions), [$"Features:{item.Key} must be true or false."]);
                }
            })
            .ValidateOnStart();

        services.AddOptions<ConnectionStringOptions>()
            .Configure(o => o.Orak = configuration.GetConnectionString(PersistenceRegistration.ConnectionStringName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Orak), "ConnectionStrings:Orak is required.")
            .ValidateOnStart();
    }

    private static bool IsHostName(string value) => Uri.CheckHostName(value) == UriHostNameType.Dns;

    private static bool IsIpAddress(string value) => IPAddress.TryParse(value, out _);

    private sealed class ConnectionStringOptions
    {
        public string? Orak { get; set; }
    }
}
