using Microsoft.AspNetCore.Components;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Web.Cms.Components.Pages.Platform;

/// <summary>The mobile number is not in the address: only the id of its account is.</summary>
public sealed partial class Audit
{
    private AuditPage? _entries;
    private IReadOnlyDictionary<Guid, string> _names = new Dictionary<Guid, string>();
    private string? _mobile;
    private string? _mobileError;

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

    protected override string Path => "/platform/audit";

    private AuditPeriod ChosenPeriod =>
        Period is { } period && Enum.IsDefined((AuditPeriod)period) ? (AuditPeriod)period : AuditPeriod.All;

    private int ActiveFilters =>
        (string.IsNullOrEmpty(ActionName) ? 0 : 1) + (ChosenPeriod == AuditPeriod.All ? 0 : 1) + (UserId is null ? 0 : 1);

    protected override async Task<Result> LoadAsync()
    {
        var filter = new AuditFilter(Tenant, UserId, ActionName, ChosenPeriod);
        var entries = await AuditLog.ListAsync(filter, PageNumber ?? 1, CancellationToken.None);
        if (!entries.IsSuccess)
        {
            return entries;
        }

        Guid?[] ids = [UserId, .. entries.Value.Items.SelectMany(e => new[] { e.ActorUserId, e.AccountId })];
        var names = await Users.NamesAsync([.. ids.OfType<Guid>().Distinct()], CancellationToken.None);
        if (names.IsSuccess)
        {
            _names = names.Value;
        }

        _entries = entries.Value;
        return Result.Success();
    }

    private async Task FindUserAsync()
    {
        _mobileError = null;
        if (string.IsNullOrWhiteSpace(_mobile))
        {
            ShowFilter(ActionName, Period, Tenant, null);
            return;
        }

        // When the list is being read, what was typed stays and can be sent again.
        await TryUseDatabaseAsync(async () =>
        {
            var user = await Users.FindAsync(_mobile, CancellationToken.None);
            if (user.IsSuccess)
            {
                ShowFilter(ActionName, Period, Tenant, user.Value);
            }
            else
            {
                _mobileError = L[user.Error!.MessageKey];
            }
        });
    }

    private void ShowFilter(string? action, int? period, string? tenant, Guid? user) => Show(new Dictionary<string, object?>
    {
        ["action"] = NullIfEmpty(action),
        ["period"] = period,
        ["tenant"] = NullIfEmpty(tenant),
        ["user"] = user,
        ["page"] = null,
    });

    private string NameOf(Guid user) => FaDigits.ToPersian(_names.GetValueOrDefault(user) ?? L["Cms.Audit.Unknown"]);

    /// <summary>Who did it and at which site, as far as there is somebody and one.</summary>
    private string Whose(AuditItem entry)
    {
        string[] parts =
        [
            .. (entry.ActorUserId ?? entry.AccountId) is { } user ? [NameOf(user)] : Array.Empty<string>(),
            .. entry.TenantId is null ? [] : new[] { FaDigits.ToPersian(entry.TenantName ?? L["Cms.Audit.Unknown"]) },
        ];
        return string.Join(" · ", parts);
    }

    private string PeriodName(AuditPeriod period) => period switch
    {
        AuditPeriod.Today => L["Cms.Orders.Today"],
        AuditPeriod.Week => L["Cms.Orders.Week"],
        AuditPeriod.Month => L["Cms.Orders.Month"],
        _ => L["Cms.List.All"],
    };
}
