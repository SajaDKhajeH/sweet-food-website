using Microsoft.AspNetCore.Components;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Cms.Components.Pages.Platform;

public sealed partial class Tenants
{
    private TenantPage? _tenants;

    [SupplyParameterFromQuery(Name = "q")]
    public string? Search { get; set; }

    [SupplyParameterFromQuery(Name = "vertical")]
    public int? Vertical { get; set; }

    [SupplyParameterFromQuery(Name = "status")]
    public int? Status { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    protected override string Path => "/platform";

    private TenantStatus? ChosenStatus => Enum.GetValues<TenantStatus>().Cast<TenantStatus?>().FirstOrDefault(s => (int?)s == Status);

    private Vertical? ChosenVertical => Enum.GetValues<Vertical>().Cast<Vertical?>().FirstOrDefault(v => (int?)v == Vertical);

    private int ActiveFilters => (ChosenStatus is null ? 0 : 1) + (ChosenVertical is null ? 0 : 1);

    private bool IsFiltered => !string.IsNullOrWhiteSpace(Search) || ActiveFilters > 0;

    protected override async Task<Result> LoadAsync()
    {
        var filter = new TenantFilter(Search, ChosenVertical, ChosenStatus);
        var tenants = await TenantQueries.ListAsync(filter, PageNumber ?? 1, CancellationToken.None);
        if (tenants.IsSuccess)
        {
            _tenants = tenants.Value;
        }

        return tenants;
    }

    private void ShowFilter(string? search, int? vertical, int? status) => Show(new Dictionary<string, object?>
    {
        ["q"] = NullIfEmpty(search),
        ["vertical"] = vertical,
        ["status"] = status,
        ["page"] = null,
    });
}
