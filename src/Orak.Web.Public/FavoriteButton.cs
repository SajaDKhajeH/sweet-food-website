namespace Orak.Web.Public;

/// <summary>The heart on the picture of a product. The form around it says what a press does.</summary>
/// <param name="Product">Its id.</param>
/// <param name="Name">Of the product.</param>
/// <param name="IsOn">Only on a page that is made for one visitor; everywhere else the script finds out.</param>
internal sealed record FavoriteButton(Guid Product, string Name, bool IsOn);
