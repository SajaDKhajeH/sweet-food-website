using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;
using Orak.Modules.Studio.Services;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>
/// Requests per client address and minute (SECURITY.md §6). Images have a budget of their own, because one page has many.
/// </summary>
internal static class PublicRateLimit
{
    public const string Checkout = "checkout";

    /// <summary>Sign-in and account of the buyer.</summary>
    public const string Account = "account";

    /// <summary>The way back from the gateway: each request may ask it a question.</summary>
    public const string PaymentReturn = "payment-return";

    /// <summary>Requests to a business that is not a shop.</summary>
    public const string Forms = "forms";

    private const string Media = "/media";
    private const string Health = "/health";

    public static IServiceCollection AddPublicRateLimit(this IServiceCollection services) => services.AddOrakRateLimiter(
        options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(Partition);

            // Looking at the form is an ordinary page view, and so is trying a code, which CodeAttempts counts.
            options.AddPolicy(Checkout, context => HttpMethods.IsPost(context.Request.Method)
                && !string.Equals(context.Request.Query["handler"], ShopAddress.CodeHandler, StringComparison.OrdinalIgnoreCase)
                ? RateLimitExtensions.PerMinute(context, Checkout, limits => limits.CheckoutPerMinutePerIp)
                : RateLimitPartition.GetNoLimiter(string.Empty));
            options.AddPolicy(Account, context => HttpMethods.IsPost(context.Request.Method)
                ? RateLimitExtensions.PerMinute(context, Account, limits => limits.AccountPerMinutePerIp)
                : RateLimitPartition.GetNoLimiter(string.Empty));
            options.AddPolicy(Forms, context => HttpMethods.IsPost(context.Request.Method)
                ? RateLimitExtensions.PerMinute(context, Forms, limits => limits.FormsPerMinutePerIp)
                : RateLimitPartition.GetNoLimiter(string.Empty));
            options.AddPolicy(PaymentReturn, context =>
                RateLimitExtensions.PerMinute(context, PaymentReturn, limits => limits.CheckoutPerMinutePerIp));
        },
        new RejectionPage(["/themes/orak-base/theme.css", TenantStylesheet.Path], Links));

    // The tenant is not known yet, so the way back is told by the address alone.
    private static IEnumerable<(string Address, string Text)> Links(HttpRequest request, IStringLocalizer<SharedResource> localizer) =>
        request.Path.StartsWithSegments(ShopAddress.Checkout) ? [(ShopAddress.Cart, localizer["Public.Checkout.BackToCart"])]
        : request.Path.StartsWithSegments("/order") ? [(request.Path.ToUriComponent(), localizer["Public.Order.Back"])]
        : request.Path.StartsWithSegments(AccountAddress.Orders) ? [(request.Path.ToUriComponent(), localizer["Public.Account.Back"])]
        : request.Path.StartsWithSegments(StudioPath.Request) ? [(StudioPath.Request, localizer["Public.Studio.BackToRequest"])]
        : [("/", localizer["Public.NotFound.Home"])];

    private static RateLimitPartition<string> Partition(HttpContext context)
    {
        var path = context.Request.Path;
        return path.StartsWithSegments(Health) ? RateLimitPartition.GetNoLimiter(Health)
            : path.StartsWithSegments(Media) || FilmEndpoints.IsFilm(path) || SewingPhotoEndpoint.IsPhoto(path)
                ? RateLimitExtensions.PerMinute(context, Media, limits => limits.MediaPerMinutePerIp)
            : RateLimitExtensions.PerMinute(context, "/", limits => limits.DefaultPerMinutePerIp);
    }
}
