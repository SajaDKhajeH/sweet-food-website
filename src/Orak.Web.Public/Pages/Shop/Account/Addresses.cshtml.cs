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

    /// <summary>From the address.</summary>
    public AddressNotice Notice { get; private set; }

    public async Task OnGetAsync(AddressNotice done, CancellationToken ct)
    {
        Addresses = await addresses.ListAsync(Buyer, ct);
        Notice = done;
    }

    public async Task<IActionResult> OnPostDeleteAsync(Guid id, CancellationToken ct) =>
        Back(await addresses.DeleteAsync(Buyer, id, ct), AddressNotice.Deleted);

    public async Task<IActionResult> OnPostUseAsync(Guid id, CancellationToken ct) =>
        Back(await addresses.UseAsync(Buyer, id, ct), AddressNotice.Chosen);

    /// <summary>An address that another window has deleted changes nothing, so nothing is said.</summary>
    private RedirectResult Back(bool isDone, AddressNotice notice) =>
        Redirect(AccountAddress.AddressesAfter(isDone ? notice : AddressNotice.None));
}
