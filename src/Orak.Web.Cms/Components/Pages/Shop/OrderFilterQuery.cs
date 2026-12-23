using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>What the address of the order list means, for the list and for its file.</summary>
internal static class OrderFilterQuery
{
    /// <summary>A value that does not exist counts as none.</summary>
    public static OrderFilter Read(string? search, int? status, int? period, int? queue)
    {
        var chosenStatus = status is { } s && Enum.IsDefined((OrderStatus)s) ? (OrderStatus)s : (OrderStatus?)null;
        return new OrderFilter(
            search,
            chosenStatus,
            period is { } p && Enum.IsDefined((OrderPeriod)p) ? (OrderPeriod)p : OrderPeriod.All,
            queue switch
            {
                { } q when Enum.IsDefined((OrderQueue)q) => (OrderQueue)q,
                _ when chosenStatus is not null || !string.IsNullOrWhiteSpace(search) => OrderQueue.All,

                // Without anything in the address, what waits for the staff.
                _ => OrderQueue.NeedsAction,
            });
    }
}
