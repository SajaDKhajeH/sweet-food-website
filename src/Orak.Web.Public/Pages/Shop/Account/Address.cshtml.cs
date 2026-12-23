using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Public.Pages.Shop.Account;

/// <summary>A new address, or one to change.</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Account)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AddressModel(CurrentBuyer currentBuyer, BuyerAddressService addresses) : BuyerPageModel(currentBuyer)
{
    [BindProperty]
    public RecipientInput Input { get; set; } = new();

    /// <summary>Null for a new one.</summary>
    [BindProperty(SupportsGet = true)]
    public Guid? Id { get; set; }

    public Error? Refusal { get; private set; }

    public IReadOnlyDictionary<string, Error> Errors { get; private set; } = new Dictionary<string, Error>();

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (Id is not { } id)
        {
            Input.Mobile = Buyer.Mobile;
            return Page();
        }

        if (await addresses.FindAsync(Buyer, id, ct) is not { } address)
        {
            return NotFound();
        }

        Input = address.ToInput();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var outcome = await addresses.SaveAsync(Buyer, Id, Input, ct);
        if (outcome.IsSaved)
        {
            return Redirect(AccountAddress.Addresses);
        }

        Refusal = outcome.Refusal;
        Errors = outcome.Errors ?? Errors;
        return Page();
    }
}
