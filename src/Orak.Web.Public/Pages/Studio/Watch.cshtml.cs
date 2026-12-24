using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Studio.Services;

namespace Orak.Web.Public.Pages.Studio;

/// <summary>One film of a private link, with the number of the customer over it.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WatchModel(ViewingService viewing) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "token")]
    public string LinkToken { get; set; } = string.Empty;

    public ViewingRoom Room { get; private set; } = null!;

    public ViewingFilm Film { get; private set; } = null!;

    public ViewingFilm? Next { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        var ticket = ViewingCookie.Read(Request);
        if (await viewing.OpenAsync(LinkToken, ticket, ct) is not { } room)
        {
            // Asks for the code, or says that the link is over.
            return Redirect(StudioAddress.Viewing(LinkToken));
        }

        var place = room.Films.ToList().FindIndex(f => f.Id == id);
        if (place < 0)
        {
            return NotFound();
        }

        (Room, Film, Next) = (room, room.Films[place], place + 1 < room.Films.Count ? room.Films[place + 1] : null);
        await viewing.CountViewAsync(LinkToken, ticket, id, ct);
        Response.Headers["Referrer-Policy"] = "strict-origin";
        return Page();
    }
}
