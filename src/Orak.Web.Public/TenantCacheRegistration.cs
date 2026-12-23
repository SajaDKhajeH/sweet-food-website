using System.Text.Json;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Configuration;
using StackExchange.Redis;

namespace Orak.Web.Public;

internal static class TenantCacheRegistration
{
    // The site works without Redis, so a visitor does not wait for one that is down.
    private const int ConnectWithinMilliseconds = 1_000;
    private const int AnswerWithinMilliseconds = 500;

    public static void AddTenantCache(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddOptions<CacheOptions>().BindConfiguration(CacheOptions.Section)
            .ValidateDataAnnotations()
            .Validate(o => string.IsNullOrWhiteSpace(o.Redis) || TryParse(o.Redis, out _), "Cache:Redis is not a connection string of Redis.")
            .ValidateOnStart();

        // Known only here, because without it nothing about Redis is registered at all.
        var chosen = builder.Configuration.GetSection(CacheOptions.Section).Get<CacheOptions>() ?? new CacheOptions();
        if (!string.IsNullOrWhiteSpace(chosen.Redis) && TryParse(chosen.Redis, out var redis))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.ConfigurationOptions = redis;
                options.InstanceName = chosen.KeyPrefix;
            });
        }

        services.AddHybridCache();

        // Prices are written as pairs.
        services.AddKeyedSingleton<JsonSerializerOptions>(typeof(IHybridCacheSerializer<>), new JsonSerializerOptions { IncludeFields = true });
        services.AddScoped<ITenantCache, TenantCache>();
    }

    private static bool TryParse(string text, out ConfigurationOptions options)
    {
        options = new ConfigurationOptions();
        try
        {
            options = ConfigurationOptions.Parse(text);
        }
        catch (ArgumentException)
        {
            return false;
        }

        options.AbortOnConnectFail = false;
        options.ConnectTimeout = ConnectWithinMilliseconds;
        options.SyncTimeout = AnswerWithinMilliseconds;
        options.AsyncTimeout = AnswerWithinMilliseconds;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        return options.EndPoints.Count > 0;
    }
}
