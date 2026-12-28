namespace Orak.Web.Public;

/// <summary>The addresses of the favourites. All of them are below one path, the only one the list of a guest is sent to.</summary>
internal static class FavoriteAddress
{
    public const string List = "/favorites";

    /// <summary>Of the form: the product.</summary>
    public const string ProductName = "product";

    public const string Add = List + "?handler=Add";

    public const string Remove = List + "?handler=Remove";

    /// <summary>Which products have a full heart, for the script.</summary>
    public const string State = List + "?handler=State";

    /// <summary>The list after a product was added without a script.</summary>
    public const string Added = List + "?added=true";
}
