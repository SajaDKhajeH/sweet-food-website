namespace Orak.Web.Public;

internal static class PageCacheRegistration
{
    // In the memory of the app. When it is full, new pages push out old ones.
    private const long MaxBytes = 64 * 1024 * 1024;
    private const long MaxBytesPerPage = 1024 * 1024;

    public static void AddPageCache(this IServiceCollection services)
    {
        services.AddSingleton<PageCache>();
        services.AddHostedService<CacheInvalidationPoller>();
        services.AddOutputCache(options =>
        {
            options.SizeLimit = MaxBytes;
            options.MaximumBodySize = MaxBytesPerPage;
            options.AddPolicy(PageCachePolicy.Plain, new PageCachePolicy(PageCachePolicy.PlainKey));
            options.AddPolicy(PageCachePolicy.List, new PageCachePolicy(PageCachePolicy.ListKey));
            options.AddPolicy(PageCachePolicy.Reviews, new PageCachePolicy(PageCachePolicy.ReviewsKey));
            options.AddPolicy(PageCachePolicy.Portfolio, new PageCachePolicy(PageCachePolicy.PortfolioKey));
            options.AddPolicy(PageCachePolicy.Product, new PageCachePolicy(PageCachePolicy.ProductKey));
        });
    }
}
