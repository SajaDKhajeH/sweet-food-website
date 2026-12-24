using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>A web application of the solution, in memory, with a valid configuration.</summary>
internal static class WebHosts
{
    public const string IpHashSalt = "test-only-salt-0123456789";

    public static WebApplicationFactory<THost> Host<THost>(
        string connectionString,
        string environment = "Development",
        Action<IWebHostBuilder>? configure = null)
        where THost : class =>
        new WebApplicationFactory<THost>().WithWebHostBuilder(builder =>
        {
            var root = Directory.CreateTempSubdirectory("orak-test-").FullName;
            builder.UseEnvironment(environment);
            builder.UseSetting("PlatformDomain", "orak.localhost");
            builder.UseSetting("CmsHost", "cms.orak.localhost");
            builder.UseSetting("ConnectionStrings:Orak", connectionString);
            builder.UseSetting("Storage:Root", root);
            builder.UseSetting("Security:IpHashSalt", IpHashSalt);
            builder.UseSetting("Logging:FilePath", Path.Combine(root, "log-.json"));

            // Tests of one host look like one client.
            builder.UseSetting("RateLimits:DefaultPerMinutePerIp", "1000000");
            builder.UseSetting("RateLimits:MediaPerMinutePerIp", "1000000");
            builder.UseSetting("RateLimits:CheckoutPerMinutePerIp", "1000000");
            builder.UseSetting("RateLimits:FormsPerMinutePerIp", "1000000");
            builder.UseSetting("RateLimits:AccountPerMinutePerIp", "1000000");
            builder.UseSetting("RateLimits:CodePerMinutePerIp", "1000000");
            builder.UseSetting("RateLimits:BuyerCodesPerHourPerIp", "1000000");
            builder.UseSetting("RateLimits:UnpaidOrdersPerMobile", "1000000");
            builder.UseSetting("RateLimits:UnpaidOrdersPerIp", "1000000");

            // Tests change something and look at the page at once.
            builder.UseSetting("Features:PageCache", "false");
            builder.UseSetting("Features:DataCache", "false");
            configure?.Invoke(builder);
        });
}
