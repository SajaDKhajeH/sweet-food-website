using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>Where a buyer reviews a product of an order, for whoever has its link (SHOP.md §13).</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Forms)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrderReviewModel(ReviewForm form, PageCache pageCache, IServiceProvider services) : PageModel
{
    // Internal, so not in the signature of a public class.
    private readonly FormTokens _tokens = services.GetRequiredService<FormTokens>();

    [BindProperty]
    public ReviewInput Input { get; set; } = new();

    public ReviewSubject Subject { get; private set; } = null!;

    public string AccessToken { get; private set; } = string.Empty;

    /// <summary>Of the line of the order.</summary>
    public int Number { get; private set; }

    public string Token { get; private set; } = string.Empty;

    /// <summary>The form has just been stored.</summary>
    public bool IsDone { get; private set; }

    /// <summary>By the property of the input.</summary>
    public IReadOnlyDictionary<string, Error> Errors { get; private set; } = new Dictionary<string, Error>();

    /// <summary>What concerns the whole form.</summary>
    public Error? Problem { get; private set; }

    // The address is the key to the order, so only the host is ever told (as on the page of the order).
    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context) =>
        Response.Headers["Referrer-Policy"] = "strict-origin";

    public async Task<IActionResult> OnGetAsync(string accessToken, int number, [FromQuery] bool done, CancellationToken ct)
    {
        if (!await TryLoadAsync(accessToken, number, ct))
        {
            return NotFound();
        }

        IsDone = done;
        Input = Subject.Review is { } review
            ? new ReviewInput { Rating = review.Rating, Fit = review.Fit, Text = review.Text, DisplayName = review.DisplayName }
            : new ReviewInput { DisplayName = Subject.SuggestedName };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string accessToken, int number, [FromForm] string? token, CancellationToken ct)
    {
        if (_tokens.Read(FormTokens.Review, token) is null)
        {
            Problem = ReviewForm.Expired;
            return await TryLoadAsync(accessToken, number, ct) ? Page() : NotFound();
        }

        var result = await form.SaveAsync(accessToken, number, Input, ct);
        if (result.IsSuccess)
        {
            await ForgetAsync(result.Value);
            return Redirect($"{ShopAddress.OrderReview(accessToken, number)}?done=true");
        }

        if (!await TryLoadAsync(accessToken, number, ct))
        {
            return NotFound();
        }

        var errors = result.Error!.Others.Prepend(result.Error).ToLookup(e => e.Details?.GetValueOrDefault(ReviewForm.ErrorField));
        Problem = errors[null].FirstOrDefault();
        Errors = errors.Where(g => g.Key is not null).ToDictionary(g => g.Key!, g => g.First());
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string accessToken, int number, CancellationToken ct)
    {
        var result = await form.DeleteAsync(accessToken, number, ct);
        if (!result.IsSuccess)
        {
            return NotFound();
        }

        await ForgetAsync(result.Value);
        return Redirect(ShopAddress.Order(accessToken));
    }

    /// <summary>What visitors saw is gone at once.</summary>
    private Task ForgetAsync(bool wasShown) => wasShown ? pageCache.ForgetCurrentAsync(HttpContext) : Task.CompletedTask;

    private async Task<bool> TryLoadAsync(string accessToken, int number, CancellationToken ct)
    {
        if (await form.FindAsync(accessToken, number, ct) is not { } subject)
        {
            return false;
        }

        (Subject, AccessToken, Number) = (subject, accessToken, number);
        Token = _tokens.Create(FormTokens.Review);
        return true;
    }
}
