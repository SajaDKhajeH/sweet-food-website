namespace Orak.Modules.Shop.Services;

/// <summary>How far a shop is on its way to the first order.</summary>
/// <param name="HasCategory">One that visitors can see; a product needs it.</param>
/// <param name="HasProduct">One that visitors can see.</param>
/// <param name="HasShipping">An active method.</param>
/// <param name="Terms">The page with the terms of the shop.</param>
/// <param name="Returns">The page about returning goods.</param>
/// <param name="HasMerchantCode">One is stored.</param>
/// <param name="IsOnlineOrderingEnabled">The shop takes orders.</param>
/// <param name="HasContact">Visitors see a phone number and an address.</param>
/// <param name="HasNotificationMobile">The owner hears of a new order.</param>
/// <param name="HasLogo">The site has its own logo; it works without one.</param>
/// <param name="HasOrders">At least one order was placed.</param>
public sealed record ShopSetup(
    bool HasCategory,
    bool HasProduct,
    bool HasShipping,
    ShopSetupPage Terms,
    ShopSetupPage Returns,
    bool HasMerchantCode,
    bool IsOnlineOrderingEnabled,
    bool HasContact,
    bool HasNotificationMobile,
    bool HasLogo,
    bool HasOrders)
{
    private bool[] Needed =>
    [
        HasContact, HasNotificationMobile, HasCategory, HasProduct, HasShipping, HasTexts, HasMerchantCode, IsOnlineOrderingEnabled,
    ];

    /// <summary>What a buyer agrees to and may return is written down.</summary>
    public bool HasTexts => Terms.IsPublished && Returns.IsPublished;

    /// <summary>Without the logo, which a shop can do without.</summary>
    public int StepCount => Needed.Length;

    public int DoneCount => Needed.Count(done => done);

    public bool IsComplete => DoneCount == StepCount;
}

/// <param name="Id">Null when there is no page at the address that ordering needs.</param>
public sealed record ShopSetupPage(Guid? Id, bool IsPublished);
