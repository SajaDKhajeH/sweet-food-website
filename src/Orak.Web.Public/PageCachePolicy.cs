using System.Globalization;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public;

/// <summary>
/// Keeps a page for all visitors who would get the same one. Not a page of a search or filter: there is no end to those.
/// </summary>
/// <param name="keyOf">
/// What of the query makes another page, in one spelling; null when the page is not to be kept. The rest of the query is
/// ignored, so no page kept here may show anything of it.
/// </param>
internal sealed class PageCachePolicy(Func<IQueryCollection, string?> keyOf) : IOutputCachePolicy
{
    /// <summary>The query changes nothing.</summary>
    public const string Plain = "page";

    /// <summary>A list of products.</summary>
    public const string List = "list";

    /// <summary>A product, which has a page for each colour.</summary>
    public const string Product = "product";

    /// <summary>All reviews of a product.</summary>
    public const string Reviews = "reviews";

    /// <summary>The works of a studio.</summary>
    public const string Portfolio = "portfolio";

    /// <summary>Only for the case that a change is not noticed.</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <summary>For a page that finds out only while it is made that it should not be kept.</summary>
    public static void DoNotKeep(HttpContext context)
    {
        if (context.Features.Get<IOutputCacheFeature>() is { } feature)
        {
            feature.Context.AllowCacheStorage = false;
        }
    }

    /// <summary>For a page that says something else from a moment on.</summary>
    public static void KeepUntil(HttpContext context, DateTimeOffset end)
    {
        var left = end - context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        if (context.Features.Get<IOutputCacheFeature>() is { } feature && left < feature.Context.ResponseExpirationTimeSpan)
        {
            feature.Context.ResponseExpirationTimeSpan = left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    public static string? PlainKey(IQueryCollection query) => string.Empty;

    public static string? ListKey(IQueryCollection query)
    {
        var asked = ProductListQuery.From(query);
        var (sort, page) = (query[ProductListQuery.SortName], query[ProductListQuery.PageName]);
        var number = 1;

        // What is on sale is in the menu, so it is asked for as often as a category.
        if ((asked with { OnlyOnSale = false }).IsFiltered
            || (sort.Count > 0 && asked.Sort is null)
            || (page.Count > 0 && (!int.TryParse(page, NumberStyles.None, CultureInfo.InvariantCulture, out number)
                || page != number.ToString(CultureInfo.InvariantCulture))))
        {
            return null;
        }

        return ShopAddress.List(string.Empty, asked, number);
    }

    public static string? PortfolioKey(IQueryCollection query)
    {
        var (service, page) = (query[StudioAddress.ServiceName], query[StudioAddress.PageName]);
        var number = 1;
        return service.Count > 1
            || (page.Count > 0 && (!int.TryParse(page, NumberStyles.None, CultureInfo.InvariantCulture, out number)
                || page != number.ToString(CultureInfo.InvariantCulture)))
                ? null
                : StudioAddress.Works(service, number);
    }

    public static string? ReviewsKey(IQueryCollection query)
    {
        var (stars, page) = (query[ShopAddress.StarsName], query[ShopAddress.PageName]);
        var (wanted, number) = (0, 1);
        return (stars.Count > 0 && (!TryRead(stars, out wanted) || wanted is < 1 or > ReviewInput.MaxRating))
            || (page.Count > 0 && !TryRead(page, out number))
                ? null
                : ShopAddress.Reviews(string.Empty, wanted == 0 ? null : wanted, number);

        // In one spelling only.
        static bool TryRead(string? text, out int value) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && text == value.ToString(CultureInfo.InvariantCulture);
    }

    public static string? ProductKey(IQueryCollection query)
    {
        var color = query[ShopAddress.ColorName];
        return query.ContainsKey(ShopAddress.QuantityName) || query.ContainsKey(ShopAddress.SizeName) ? null
            : color.Count == 0 ? string.Empty
            : Guid.TryParseExact(color, "N", out var id) ? id.ToString("N")
            : null;
    }

    public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        var http = context.HttpContext;

        // Not from the constructor: the cache needs the store, whose options hold this policy.
        var cache = http.RequestServices.GetRequiredService<PageCache>();
        var isRead = HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method);
        if (!isRead
            || !cache.IsUsable
            || http.RequestServices.GetRequiredService<ITenantContext>().Tenant is not { Status: TenantStatus.Active } tenant
            || keyOf(http.Request.Query) is not { } key)
        {
            context.EnableOutputCaching = false;
            return ValueTask.CompletedTask;
        }

        context.EnableOutputCaching = true;
        context.AllowCacheLookup = true;
        context.AllowCacheStorage = true;
        context.AllowLocking = true;
        context.ResponseExpirationTimeSpan = Lifetime;
        context.Tags.Add(PageCache.TagOf(tenant.Id));

        // Besides scheme, host and path.
        var values = context.CacheVaryByRules.VaryByValues;
        values["tenant"] = tenant.Id.ToString("N");
        values["version"] = cache.VersionOf(tenant.Id).ToString(CultureInfo.InvariantCulture);
        values["query"] = key;

        // The number in the header is all that a page shows of the visitor.
        values["cart"] = CartCookie.Read(http.Request).Entries.Count.ToString(CultureInfo.InvariantCulture);

        // A browser asks each time, and is told briefly when it has the page already. The tag names the making of the page,
        // not its content; weak, because the page is compressed later.
        http.Response.Headers.CacheControl = "private, no-cache";
        http.Response.Headers.ETag = $"W/\"{Guid.NewGuid():N}\"";
        return ValueTask.CompletedTask;
    }

    public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellation) => ValueTask.CompletedTask;

    public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        var response = context.HttpContext.Response;
        if (response.StatusCode != StatusCodes.Status200OK || response.Headers.SetCookie.Count > 0)
        {
            context.AllowCacheStorage = false;
        }

        if (!response.HasStarted && response.StatusCode != StatusCodes.Status200OK)
        {
            // What stands there instead, such as the error page, is not this page.
            response.Headers.Remove("ETag");
        }

        return ValueTask.CompletedTask;
    }
}
