using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Orak.Web.Public.Pages;

/// <summary>
/// The body of an answer that has a status but no content, such as 404. Shown in the layout of the site; unhandled
/// exceptions are not, because their cause may be in the layout (ErrorPageExceptionHandler).
/// </summary>
[IgnoreAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ErrorModel : PageModel
{
    public const string Path = "/error";

    public bool IsNotFound { get; private set; }

    public IActionResult OnGet() => Show();

    public IActionResult OnPost() => Show();

    private IActionResult Show()
    {
        // Somebody who opens this address finds nothing there either.
        if (HttpContext.Features.Get<IStatusCodeReExecuteFeature>() is not { } original)
        {
            return NotFound();
        }

        IsNotFound = original.OriginalStatusCode == StatusCodes.Status404NotFound;
        Response.Headers["X-Robots-Tag"] = "noindex";
        return Page();
    }
}
