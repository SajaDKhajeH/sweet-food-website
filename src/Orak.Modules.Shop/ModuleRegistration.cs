using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Reports;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop;

public static class ShopModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(ShopModuleRegistration).Assembly;

    public static IServiceCollection AddShopModule(this IServiceCollection services)
    {
        services.AddScoped<IVerticalTemplate, ShopVerticalTemplate>();
        services.AddScoped<IMediaOwnerNames, ShopMediaOwnerNames>();
        services.AddScoped<ShopCategoryService>();
        services.AddScoped<ShopProductService>();
        services.AddScoped<ShopCatalogReader>();
        services.AddScoped<DiscountReader>();
        services.AddScoped<CartPricer>();
        services.AddScoped<DiscountService>();
        services.AddScoped<ShopCartReader>();
        services.AddScoped<CheckoutService>();
        services.AddScoped<OrderReader>();
        services.AddScoped<LoginCodeDelivery>();
        services.AddSingleton<BuyerLoginFlows>();
        services.AddScoped<BuyerLoginService>();
        services.AddScoped<BuyerSessions>();
        services.AddScoped<BuyerAddressService>();
        services.AddScoped<FavoriteService>();
        services.AddScoped<OrderService>();
        services.AddScoped<OrderMessages>();
        services.AddScoped<OrderReturnService>();
        services.AddScoped<ManualOrderService>();
        services.AddScoped<PaymentReviewService>();
        services.AddScoped<SalesReportService>();
        services.AddScoped<PaymentsReportService>();
        services.AddScoped<StockReportService>();
        services.AddScoped<StockTurnReportService>();
        services.AddScoped<BestSellersReportService>();
        services.AddScoped<UnfinishedReportService>();
        services.AddScoped<PlacesReportService>();
        services.AddScoped<DiscountsReportService>();
        services.AddScoped<ShippingSpeedReportService>();
        services.AddScoped<BuyersReportService>();
        services.AddScoped<BuyerFileService>();
        services.AddScoped<ShopExportService>();
        services.AddScoped<PriceChangeService>();
        services.AddScoped<PaymentService>();
        services.AddSingleton<PaymentReconciliation>();
        services.AddSingleton(sp => new PaymentGateways(ListGateways(sp, sp.GetRequiredService<IOptions<PaymentOptions>>().Value)));
        services.AddScoped<ShippingMethodService>();
        services.AddScoped<ShopSettingsService>();
        services.AddScoped<LengthGuideReader>();
        services.AddScoped<LengthGuideService>();
        services.AddScoped<SizeChartService>();
        services.AddScoped<StockAlertForm>();
        services.AddSingleton<StockAlertDispatcher>();
        services.AddScoped<SewingService>();
        services.AddScoped<SewingReader>();
        services.AddScoped<ReviewForm>();
        services.AddScoped<ReviewReader>();
        services.AddScoped<ReviewService>();
        services.AddScoped<ShopSetupReader>();
        services.AddScoped<ShopHealthService>();
        services.AddScoped<StorePageService>();
        services.AddScoped<ShopSitemapReader>();
        services.AddScoped<StorePageReader>();
        services.AddScoped<TrustBadgeReader>();
        services.AddScoped<DomainProofReader>();
        return services;
    }

    /// <summary>All of them real, all on the test side of their company, or all fake: never a mixture.</summary>
    private static IReadOnlyList<IPaymentGateway> ListGateways(IServiceProvider services, PaymentOptions options)
    {
        switch (options.Provider)
        {
            case PaymentOptions.FakeProvider:
                return [.. Enum.GetValues<OnlinePaymentMethod>().Select(method => new FakePaymentGateway(method))];
            case PaymentOptions.ZarinpalProvider:
                List<IPaymentGateway> gateways =
                [
                    new ZarinpalPaymentGateway(
                        ZarinpalPaymentGateway.CreateClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }),
                        options.Sandbox,
                        services.GetRequiredService<ILogger<ZarinpalPaymentGateway>>()),
                    new DigipayGateway(CreateClient(), options.Sandbox, services.GetRequiredService<ILogger<DigipayGateway>>()),
                ];
                if ((options.Sandbox ? options.SnappPaySandboxHost : SnappPayGateway.RealHost) is { } host)
                {
                    gateways.Add(new SnappPayGateway(
                        CreateClient(), host, options.Sandbox, services.GetRequiredService<ILogger<SnappPayGateway>>()));
                }

                return gateways;
            default:
                return [];
        }

        // Passwords are sent, so nobody leads them somewhere else.
        static HttpClient CreateClient() => InstallmentHttp.CreateClient(
            new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5), AllowAutoRedirect = false });
    }
}
