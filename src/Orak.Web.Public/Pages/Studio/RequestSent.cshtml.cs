using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Orak.Web.Public.Pages.Studio;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class RequestSentModel : PageModel
{
    /// <summary>Null unless the address holds something that looks like one: nobody else's text belongs on this page.</summary>
    public string? Code { get; private set; }

    public void OnGet([FromQuery(Name = StudioAddress.CodeName)] string? code) =>
        Code = code is not null && ReferenceCode().IsMatch(code) ? code : null;

    [GeneratedRegex(@"\A[A-Z]{2}-[0-9]{6}-[2-9A-Z]{4}\z")]
    private static partial Regex ReferenceCode();
}
