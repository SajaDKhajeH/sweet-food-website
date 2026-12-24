using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>Where a visitor leaves a number to hear when a size or colour is back (SHOP.md §12).</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Forms)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StockAlertModel(ShopCatalogReader catalog, StockAlertForm form, CurrentBuyer currentBuyer, IServiceProvider services) : PageModel
{
    // Internal, so not in the signature of a public class.
    private readonly FormTokens _tokens = services.GetRequiredService<FormTokens>();

    [BindProperty]
    public StockAlertInput Input { get; set; } = new();

    public ShopProductDetails Product { get; private set; } = null!;

    /// <summary>What is sold out; empty when all of it is back.</summary>
    public IReadOnlyList<ShopProductColor> Choices { get; private set; } = [];

    public string Token { get; private set; } = string.Empty;

    public bool IsSent { get; private set; }

    /// <summary>By the property of the input.</summary>
    public IReadOnlyDictionary<string, Error> Errors { get; private set; } = new Dictionary<string, Error>();

    /// <summary>What concerns the whole form.</summary>
    public Error? Problem { get; private set; }

    public async Task<IActionResult> OnGetAsync(
        string slug, [FromQuery(Name = ShopAddress.SizeName)] string? variant, [FromQuery] bool sent, CancellationToken ct)
    {
        if (!await TryLoadAsync(slug, ct))
        {
            return NotFound();
        }

        IsSent = sent;
        Token = _tokens.Create(FormTokens.StockAlert);
        Input = new StockAlertInput
        {
            VariantId = Guid.TryParse(variant, out var id) ? id : Choices is [var only] ? only.Id : null,
            Mobile = await currentBuyer.GetAsync(ct) is { } buyer ? FaDigits.ToPersian(buyer.Mobile) : null,
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string slug, [FromForm] string? token, [FromForm] string? website, CancellationToken ct)
    {
        if (!await TryLoadAsync(slug, ct))
        {
            return NotFound();
        }

        var done = $"{ShopAddress.StockAlert(slug)}?sent=true";
        if (!string.IsNullOrEmpty(website))
        {
            // A program: it is told what a person would be told, and nothing is stored.
            return Redirect(done);
        }

        if (_tokens.Read(FormTokens.StockAlert, token) is null)
        {
            Problem = StockAlertForm.Expired;
            Token = _tokens.Create(FormTokens.StockAlert);
            return Page();
        }

        var result = await form.SubmitAsync(Input, ct);
        if (result.IsSuccess)
        {
            return Redirect(done);
        }

        var errors = result.Error!.Others.Prepend(result.Error).ToLookup(e => e.Details?.GetValueOrDefault(StockAlertForm.ErrorField));
        Problem = errors[null].FirstOrDefault();
        Errors = errors.Where(g => g.Key is not null).ToDictionary(g => g.Key!, g => g.First());
        Token = token!;
        return Page();
    }

    private async Task<bool> TryLoadAsync(string slug, CancellationToken ct)
    {
        if (await catalog.FindProductAsync(slug, ct) is not { Garment.OffersStockAlerts: true } product)
        {
            return false;
        }

        Product = product;
        Choices = product.SoldOut;
        return true;
    }
}
