using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop;

public static class ShopModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(ShopModuleRegistration).Assembly;

    public static IServiceCollection AddShopModule(this IServiceCollection services)
    {
        services.AddScoped<IVerticalTemplate, ShopVerticalTemplate>();
        services.AddScoped<ShopCategoryService>();
        services.AddScoped<ShopProductService>();
        services.AddScoped<ShopCatalogReader>();
        services.AddScoped<ShopCartReader>();
        services.AddScoped<CheckoutService>();
        services.AddScoped<OrderReader>();
        services.AddScoped<ShippingMethodService>();
        services.AddScoped<ShopSettingsService>();
        services.AddScoped<StorePageService>();
        services.AddScoped<StorePageReader>();
        return services;
    }
}
