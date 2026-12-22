using Microsoft.AspNetCore.Components;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Cms.Components.Pages.Platform;

/// <summary>The filter lives in the address, so that "back" from a tenant returns to the same list.</summary>
public sealed partial class Tenants
{
    private TenantPage? _tenants;
    private string? _error;
    private bool _loading;
    private bool _stale;

    [SupplyParameterFromQuery(Name = "q")]
    public string? Search { get; set; }

    [SupplyParameterFromQuery(Name = "vertical")]
    public int? Vertical { get; set; }

    [SupplyParameterFromQuery(Name = "status")]
    public int? Status { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    private TenantStatus? ChosenStatus => Enum.GetValues<TenantStatus>().Cast<TenantStatus?>().FirstOrDefault(s => (int?)s == Status);

    private Vertical? ChosenVertical => Enum.GetValues<Vertical>().Cast<Vertical?>().FirstOrDefault(v => (int?)v == Vertical);

    private bool IsFiltered => !string.IsNullOrWhiteSpace(Search) || ChosenStatus is not null || ChosenVertical is not null;

    private int PageCount => (_tenants!.TotalCount + PlatformTenantQueries.PageSize - 1) / PlatformTenantQueries.PageSize;

    protected override async Task OnParametersSetAsync()
    {
        // The address can change while the last list is still being read, and the database context does one thing at
        // a time. The call that is under way then reads once more.
        _stale = true;
        if (_loading)
        {
            return;
        }

        _loading = true;
        try
        {
            while (_stale)
            {
                _stale = false;
                var filter = new TenantFilter(Search, ChosenVertical, ChosenStatus);
                var tenants = await TenantQueries.ListAsync(filter, PageNumber ?? 1, CancellationToken.None);
                if (tenants.IsSuccess)
                {
                    _tenants = tenants.Value;
                }
                else
                {
                    _error = L[tenants.Error!.MessageKey];
                }
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void Show(string? search, int? vertical, int? status, int page) =>
        Navigation.NavigateTo(
            Navigation.GetUriWithQueryParameters(new Dictionary<string, object?>
            {
                ["q"] = string.IsNullOrWhiteSpace(search) ? null : search,
                ["vertical"] = vertical,
                ["status"] = status,
                ["page"] = page > 1 ? page : null,
            }),
            replace: true);

    private string StatusName(TenantStatus? status) =>
        status is { } value ? TenantStatusNames.For(L, value) : L["Cms.List.All"];

    private string VerticalName(Vertical? vertical) =>
        vertical is { } value ? VerticalNames.For(L, value) : L["Cms.List.All"];
}
