using System.Globalization;
using Orak.Modules.Studio.Services;

namespace Orak.Web.Public;

/// <summary>The addresses of STUDIO.md §2, encoded.</summary>
internal static class StudioAddress
{
    /// <summary>Of the portfolio and the request form: the service, by its slug.</summary>
    public const string ServiceName = "service";

    public const string PageName = "page";

    /// <summary>Of the request form: what is asked for.</summary>
    public const string KindName = "kind";

    /// <summary>Of the page after the form.</summary>
    public const string CodeName = "code";

    public const string RequestSent = StudioPath.Request + "/sent";

    public static string Offering(string slug) => StudioPath.Offering + Uri.EscapeDataString(slug);

    public static string Work(string slug) => StudioPath.Work + Uri.EscapeDataString(slug);

    /// <param name="offeringSlug">Null for the works of every service.</param>
    /// <param name="page">Counted from 1.</param>
    public static string Works(string? offeringSlug, int page = 1)
    {
        var query = new List<string>();
        if (offeringSlug is not null)
        {
            query.Add($"{ServiceName}={Uri.EscapeDataString(offeringSlug)}");
        }

        if (page > 1)
        {
            query.Add(string.Create(CultureInfo.InvariantCulture, $"{PageName}={page}"));
        }

        return query.Count == 0 ? StudioPath.Portfolio : $"{StudioPath.Portfolio}?{string.Join('&', query)}";
    }

    public static string Request(string? offeringSlug) =>
        offeringSlug is null ? StudioPath.Request : $"{StudioPath.Request}?{ServiceName}={Uri.EscapeDataString(offeringSlug)}";

    public static string Sent(string code) => $"{RequestSent}?{CodeName}={Uri.EscapeDataString(code)}";

    public static string PublicFilm(Guid id) => $"{StudioPath.PublicFilm}{id:N}";

    /// <summary>The private link itself.</summary>
    public static string Viewing(string token) => StudioPath.Viewing + token;

    public static string ViewingSend(string token) => $"{Viewing(token)}?handler=Send";

    public static string Watch(string token, Guid film) => $"{Viewing(token)}/{film:N}";

    /// <summary>The file of a film behind a private link.</summary>
    public static string ViewingFilm(string token, Guid film) => $"{Viewing(token)}/film/{film:N}";
}
