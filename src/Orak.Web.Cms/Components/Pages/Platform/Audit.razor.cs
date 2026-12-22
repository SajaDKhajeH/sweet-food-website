using Microsoft.AspNetCore.Components;
using Orak.Modules.Platform.Services;

namespace Orak.Web.Cms.Components.Pages.Platform;

/// <summary>The filter lives in the address, except the mobile number: only the id of its account does.</summary>
public sealed partial class Audit
{
    private AuditPage? _entries;
    private IReadOnlyDictionary<Guid, string> _names = new Dictionary<Guid, string>();
    private string? _mobile;
    private string? _mobileError;
    private string? _error;
    private bool _loading;
    private bool _stale;

    [SupplyParameterFromQuery(Name = "action")]
    public string? ActionName { get; set; }

    [SupplyParameterFromQuery(Name = "period")]
    public int? Period { get; set; }

    [SupplyParameterFromQuery(Name = "tenant")]
    public string? Tenant { get; set; }

    [SupplyParameterFromQuery(Name = "user")]
    public Guid? UserId { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    private AuditPeriod ChosenPeriod =>
        Period is { } period && Enum.IsDefined((AuditPeriod)period) ? (AuditPeriod)period : AuditPeriod.All;

    private int PageCount => (_entries!.TotalCount + AuditLogReader.PageSize - 1) / AuditLogReader.PageSize;

    protected override async Task OnParametersSetAsync()
    {
        // As in Tenants: one read at a time, and once more when the address changed meanwhile.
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
                await LoadAsync();
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task LoadAsync()
    {
        var filter = new AuditFilter(Tenant, UserId, ActionName, ChosenPeriod);
        var entries = await AuditLog.ListAsync(filter, PageNumber ?? 1, CancellationToken.None);
        if (!entries.IsSuccess)
        {
            _error = L[entries.Error!.MessageKey];
            return;
        }

        Guid?[] ids = [UserId, .. entries.Value.Items.SelectMany(e => new[] { e.ActorUserId, e.AccountId })];
        var names = await Users.NamesAsync([.. ids.OfType<Guid>().Distinct()], CancellationToken.None);
        if (names.IsSuccess)
        {
            _names = names.Value;
        }

        _entries = entries.Value;
    }

    private async Task FindUserAsync()
    {
        _mobileError = null;
        if (string.IsNullOrWhiteSpace(_mobile))
        {
            Show(ActionName, Period, Tenant, null, 1);
            return;
        }

        // The list is being read; what was typed stays and can be sent again.
        if (_loading)
        {
            return;
        }

        _loading = true;
        try
        {
            var user = await Users.FindAsync(_mobile, CancellationToken.None);
            if (user.IsSuccess)
            {
                Show(ActionName, Period, Tenant, user.Value, 1);
            }
            else
            {
                _mobileError = L[user.Error!.MessageKey];
            }
        }
        finally
        {
            _loading = false;
        }

        // The address changed while the account was looked up.
        if (_stale)
        {
            await OnParametersSetAsync();
        }
    }

    private void Show(string? action, int? period, string? tenant, Guid? user, int page) =>
        Navigation.NavigateTo(
            Navigation.GetUriWithQueryParameters(new Dictionary<string, object?>
            {
                ["action"] = string.IsNullOrEmpty(action) ? null : action,
                ["period"] = period is null or (int)AuditPeriod.All ? null : period,
                ["tenant"] = string.IsNullOrWhiteSpace(tenant) ? null : tenant,
                ["user"] = user,
                ["page"] = page > 1 ? page : null,
            }),
            replace: true);

    private string NameOf(Guid user) => _names.GetValueOrDefault(user) ?? L["Cms.Audit.Unknown"];

    private string PeriodName(AuditPeriod period) => period switch
    {
        AuditPeriod.Today => L["Cms.Orders.Today"],
        AuditPeriod.Week => L["Cms.Orders.Week"],
        AuditPeriod.Month => L["Cms.Orders.Month"],
        _ => L["Cms.List.All"],
    };
}
