using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Public.Pages.Studio;

/// <summary>A private link: first its code, then its films (STUDIO.md §5).</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Account)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ViewingModel(ViewingService viewing) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "token")]
    public string LinkToken { get; set; } = string.Empty;

    /// <summary>What everybody sees who has the address.</summary>
    public ViewingDoor Door { get; private set; } = null!;

    /// <summary>What the browser sees that entered the code.</summary>
    public ViewingRoom? Room { get; private set; }

    public Error? Problem { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Room = await viewing.OpenAsync(LinkToken, ViewingCookie.Read(Request), ct);
        return Room is null ? await ShowDoorAsync(null, ct) : Private(Page());
    }

    public async Task<IActionResult> OnPostAsync(string? code, CancellationToken ct)
    {
        var entered = await viewing.EnterCodeAsync(LinkToken, code, ct);
        if (!entered.IsSuccess)
        {
            return await ShowDoorAsync(entered.Error, ct);
        }

        ViewingCookie.Write(Response, LinkToken, entered.Value);
        return Redirect(StudioAddress.Viewing(LinkToken));
    }

    public async Task<IActionResult> OnPostSendAsync(CancellationToken ct)
    {
        var sent = await viewing.SendCodeAsync(LinkToken, ct);
        return sent.IsSuccess ? Redirect(StudioAddress.Viewing(LinkToken)) : await ShowDoorAsync(sent.Error, ct);
    }

    private async Task<IActionResult> ShowDoorAsync(Error? problem, CancellationToken ct)
    {
        if (await viewing.FindAsync(LinkToken, ct) is not { } door)
        {
            return NotFound();
        }

        (Door, Problem) = (door, problem);
        if (door.IsOver)
        {
            Response.StatusCode = StatusCodes.Status410Gone;
        }

        return Private(Page());
    }

    // The address is half of the secret, so no other site learns it from a link on the page.
    private PageResult Private(PageResult page)
    {
        Response.Headers["Referrer-Policy"] = "strict-origin";
        return page;
    }
}
