namespace Orak.Modules.Shop.Services;

/// <summary>How far a shop is on its way to the first order.</summary>
/// <param name="HasProduct">One that visitors can see.</param>
/// <param name="HasShipping">An active method.</param>
/// <param name="HasPages">The two pages that ordering needs are published.</param>
/// <param name="HasMerchantCode">One is stored.</param>
/// <param name="IsOnlineOrderingEnabled">The shop takes orders.</param>
public sealed record ShopSetup(
    bool HasProduct, bool HasShipping, bool HasPages, bool HasMerchantCode, bool IsOnlineOrderingEnabled)
{
    public bool IsComplete => HasProduct && HasShipping && HasPages && HasMerchantCode && IsOnlineOrderingEnabled;
}
