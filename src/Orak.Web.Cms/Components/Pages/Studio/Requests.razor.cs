using Microsoft.AspNetCore.Components;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;

namespace Orak.Web.Cms.Components.Pages.Studio;

/// <summary>The requests by what has to be done with them; a search looks in all of them.</summary>
public sealed partial class Requests
{
    private StudioRequestPage? _requests;
    private StudioRequestCounts? _counts;
    private IReadOnlyList<StaffMember> _staff = [];

    [SupplyParameterFromQuery(Name = "queue")]
    public int? Queue { get; set; }

    [SupplyParameterFromQuery(Name = "q")]
    public string? Search { get; set; }

    [SupplyParameterFromQuery(Name = "status")]
    public int? Status { get; set; }

    [SupplyParameterFromQuery(Name = "kind")]
    public int? Kind { get; set; }

    [SupplyParameterFromQuery(Name = "person")]
    public Guid? Person { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    protected override string Path => "/studio/requests";

    private StudioRequestFilter Filter
    {
        get
        {
            var queue = Queue is { } typed && Enum.IsDefined((StudioRequestQueue)typed) ? (StudioRequestQueue)typed : StudioRequestQueue.Open;
            return new StudioRequestFilter(
                Search,
                queue,
                queue == StudioRequestQueue.All && Status is { } status && status is >= 1 and <= 6 ? (StudioRequestStatus)status : null,
                Kind is 1 or 2 ? (StudioRequestKind)Kind : null,
                Person);
        }
    }

    private int ActiveFilters => (Filter.Status is null ? 0 : 1) + (Filter.Kind is null ? 0 : 1) + (Filter.AssignedTo is null ? 0 : 1);

    private bool IsFiltered => !string.IsNullOrWhiteSpace(Search) || ActiveFilters > 0;

    protected override async Task<Result> LoadAsync()
    {
        var counts = await RequestService.CountAsync(CancellationToken.None);
        if (!counts.IsSuccess)
        {
            return counts;
        }

        var requests = await RequestService.ListAsync(Filter, PageNumber ?? 1, CancellationToken.None);
        if (!requests.IsSuccess)
        {
            return requests;
        }

        if (_staff.Count == 0 && await RequestService.ListStaffAsync(CancellationToken.None) is { IsSuccess: true } staff)
        {
            _staff = staff.Value;
        }

        (_counts, _requests) = (counts.Value, requests.Value);
        if (await RequestService.CountOpenAsync(CancellationToken.None) is { IsSuccess: true } open)
        {
            Work.Report(open.Value);
        }

        return Result.Success();
    }

    private static string AddressOf(StudioRequestQueue queue) =>
        queue == StudioRequestQueue.Open ? "/studio/requests" : $"/studio/requests?queue={(int)queue}";

    // Somebody who looks for one request does not care how far it is.
    private void ShowFilter(string? search, int? status, int? kind, Guid? person) => Show(new Dictionary<string, object?>
    {
        ["queue"] = search != Search ? (int)StudioRequestQueue.All : Queue,
        ["q"] = NullIfEmpty(search),
        ["status"] = status,
        ["kind"] = kind,
        ["person"] = person,
        ["page"] = null,
    });
}
