using Orak.Modules.Content.Services;
using Orak.Modules.Shop.Services;
using Orak.Modules.Studio.Services;

namespace Orak.Web.Public;

/// <summary>What the footer needs of the layout, which has read it already.</summary>
/// <param name="IsShop">False also for a shop that is still being set up.</param>
/// <param name="HasAccount">Whether buyers can sign in.</param>
public sealed record FooterModel(
    SiteProfile Site, bool IsShop, IReadOnlyList<ShopCategoryLink> Categories, bool HasAccount)
{
    /// <summary>The first ones only: the header and the list of all products have them all.</summary>
    public const int MaxCategories = 6;

    /// <summary>What the site of a studio leads to; null for other sites.</summary>
    public StudioFrame? Studio { get; init; }
}
