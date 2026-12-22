using System.Net;
using System.Text.RegularExpressions;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>Fills in and posts a form of a static page as a browser would, hidden fields included.</summary>
internal static partial class PageForm
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <param name="client">Holds the cookies.</param>
    /// <param name="path">Of the page.</param>
    /// <param name="html">The page as it was received.</param>
    /// <param name="handler">The name of the form.</param>
    /// <param name="values">Must be fields the form renders.</param>
    public static async Task<string> Post(
        HttpClient client, string path, string html, string handler, params (string Field, string Value)[] values)
    {
        var response = await client.PostAsync(path, Fill(html, handler, values), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Ct));
    }

    public static FormUrlEncodedContent Fill(string html, string handler, params (string Field, string Value)[] values)
    {
        var form = Form().Matches(html).Select(m => m.Value)
            .SingleOrDefault(f => f.Contains($"value=\"{handler}\"", StringComparison.Ordinal))
            .ShouldNotBeNull($"the page has no form '{handler}'");
        var fields = Input().Matches(form)
            .Select(i => Attribute().Matches(i.Value).ToDictionary(
                a => a.Groups["name"].Value,
                a => WebUtility.HtmlDecode(a.Groups["value"].Value)))
            .ToDictionary(a => a["name"], a => a.GetValueOrDefault("value", string.Empty));
        foreach (var (field, value) in values)
        {
            fields.ShouldContainKey(field);
            fields[field] = value;
        }

        return new FormUrlEncodedContent(fields);
    }

    [GeneratedRegex("<form\\b.*?</form>", RegexOptions.Singleline)]
    private static partial Regex Form();

    [GeneratedRegex("<input\\b[^>]*>")]
    private static partial Regex Input();

    [GeneratedRegex("(?<name>[\\w-]+)=\"(?<value>[^\"]*)\"")]
    private static partial Regex Attribute();
}
