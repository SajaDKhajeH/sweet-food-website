using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Public.Pages.Studio;

/// <summary>Where a visitor asks for films or a call (STUDIO.md §4).</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Forms)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RequestModel(StudioRequestForm form, StudioSiteReader site, IServiceProvider services) : PageModel
{
    // Internal, so not in the signature of a public class.
    private readonly FormTokens _tokens = services.GetRequiredService<FormTokens>();

    [BindProperty]
    public StudioRequestInput Input { get; set; } = new();

    public string Token { get; private set; } = string.Empty;

    public IReadOnlyList<OfferingChoice> Offerings { get; private set; } = [];

    /// <summary>By the property of the input.</summary>
    public IReadOnlyDictionary<string, Error> Errors { get; private set; } = new Dictionary<string, Error>();

    /// <summary>What concerns the whole form.</summary>
    public Error? Problem { get; private set; }

    public async Task OnGetAsync(
        [FromQuery(Name = StudioAddress.ServiceName)] string? service, [FromQuery(Name = StudioAddress.KindName)] StudioRequestKind? kind, CancellationToken ct)
    {
        Input = new StudioRequestInput { Kind = kind ?? StudioRequestKind.Samples };
        await PrepareAsync(ct);
        if (service is not null && (await site.GetFrameAsync(ct)).Offerings.FirstOrDefault(o => o.Slug == service) is { } asked)
        {
            Input.OfferingId = Offerings.FirstOrDefault(o => o.Title == asked.Title)?.Id;
        }
    }

    public async Task<IActionResult> OnPostAsync([FromForm] string? token, [FromForm] string? website, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(website))
        {
            // A program: it is told what a person would be told, and nothing is stored.
            return Redirect(StudioAddress.RequestSent);
        }

        if (_tokens.Read(FormTokens.StudioRequest, token) is not { } formId)
        {
            Problem = StudioRequestForm.Expired;
            await PrepareAsync(ct);
            return Page();
        }

        var sent = await form.SubmitAsync(formId, Input, ct);
        if (sent.IsSuccess)
        {
            return Redirect(StudioAddress.Sent(sent.Value));
        }

        var errors = sent.Error!.Others.Prepend(sent.Error).ToLookup(e => e.Details?.GetValueOrDefault(StudioRequestForm.ErrorField));
        Problem = errors[null].FirstOrDefault();
        Errors = errors.Where(g => g.Key is not null).ToDictionary(g => g.Key!, g => g.First());
        Token = token!;
        Offerings = await site.ListChoicesAsync(ct);
        return Page();
    }

    private async Task PrepareAsync(CancellationToken ct)
    {
        Token = _tokens.Create(FormTokens.StudioRequest);
        Offerings = await site.ListChoicesAsync(ct);
    }
}
