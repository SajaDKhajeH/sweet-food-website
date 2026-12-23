using Microsoft.Extensions.Localization;

namespace Orak.Web.Common;

/// <summary>What an app adds to the page of a request that its rate limit refused.</summary>
/// <param name="Stylesheets">Addresses.</param>
/// <param name="Links">Where the visitor can go on, and what the link says.</param>
internal sealed record RejectionPage(
    IReadOnlyList<string> Stylesheets,
    Func<HttpRequest, IStringLocalizer<SharedResource>, IEnumerable<(string Address, string Text)>> Links);
