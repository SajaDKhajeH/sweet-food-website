namespace Orak.Modules.Studio.Services;

/// <summary>The decoded paths of the site of a studio (STUDIO.md §2).</summary>
public static class StudioPath
{
    public const string Offerings = "/services";

    public const string Portfolio = "/portfolio";

    /// <summary>Before the slug.</summary>
    public const string Offering = Offerings + "/";

    /// <summary>Before the slug.</summary>
    public const string Work = Portfolio + "/";

    public const string About = "/about";

    public const string Contact = "/contact";

    public const string Request = "/request";

    /// <summary>Before the token of a viewing link.</summary>
    public const string Viewing = "/v/";

    /// <summary>Before the id of a public film.</summary>
    public const string PublicFilm = "/film/";
}
