using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class ShippingMethodEdit
{
    protected override string List => "/shop/shipping";

    protected override string? NameOf(ShippingMethodInput input) => input.Name;

    protected override (string Title, string Question) AskToDelete(string name) =>
        (L["Cms.Shipping.DeleteTitle"], L["Cms.Shipping.DeleteQuestion", name]);

    protected override Task<Result<ShippingMethodInput>> ReadAsync(Guid id) => ShippingService.GetAsync(id, CancellationToken.None);

    // Finished even if the page is closed meanwhile: the user has pressed the button.
    protected override async Task<Result> StoreAsync(ShippingMethodInput input) =>
        await ShippingService.SaveAsync(Id, input, CancellationToken.None);

    protected override Task<Result> RemoveAsync(Guid id) => ShippingService.DeleteAsync(id, CancellationToken.None);
}
