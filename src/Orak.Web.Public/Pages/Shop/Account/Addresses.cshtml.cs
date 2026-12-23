using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop.Account;

[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Account)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AddressesModel(CurrentBuyer currentBuyer, BuyerAddressService addresses) : BuyerPageModel(currentBuyer)
{
    public IReadOnlyList<SavedAddress> Addresses { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct) => Addresses = await addresses.ListAsync(Buyer, ct);

    public async Task<IActionResult> OnPostDeleteAsync(Guid id, CancellationToken ct)
    {
        await addresses.DeleteAsync(Buyer, id, ct);
        return Redirect(AccountAddress.Addresses);
    }
}
