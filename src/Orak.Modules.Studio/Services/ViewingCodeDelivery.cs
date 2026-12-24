using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;

namespace Orak.Modules.Studio.Services;

/// <summary>
/// How the code of a viewing link reaches the customer: by SMS or, on a test site whose owner wants that, on the page.
/// </summary>
public sealed class ViewingCodeDelivery(
    OrakDbContext db, IHostEnvironment environment, IOptions<PaymentOptions> payments, IOptions<SmsOptions> sms)
{
    private bool? _isShown;

    /// <summary>
    /// Whether this server lets a studio show the code. With it the address of a link alone opens the films, so never in
    /// Production and never where real money is paid, whatever the environment is called.
    /// </summary>
    public bool CanBeShown => !environment.IsProduction() && payments.Value.IsTest;

    /// <summary>Whether the code stands on the page instead of being sent.</summary>
    internal async Task<bool> IsShownAsync(CancellationToken ct) =>
        CanBeShown && (_isShown ??= await db.Set<StudioSettings>().AnyAsync(s => s.ShowsViewingCode, ct));

    /// <summary>False where no code would arrive.</summary>
    internal async Task<bool> WorksAsync(CancellationToken ct) =>
        sms.Value.Provider != SmsOptions.FakeProvider || !string.IsNullOrEmpty(sms.Value.FakeFile) || await IsShownAsync(ct);
}
