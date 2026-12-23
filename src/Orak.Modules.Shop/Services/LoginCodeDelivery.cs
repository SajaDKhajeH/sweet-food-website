using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// How the code of a sign-in reaches the buyer: by SMS or, on a test site whose owner wants that, on the page itself.
/// </summary>
public sealed class LoginCodeDelivery(
    OrakDbContext db, IHostEnvironment environment, IOptions<PaymentOptions> payments, IOptions<SmsOptions> sms)
{
    private bool? _isShown;

    /// <summary>
    /// Whether this server lets a shop show the code. With it anybody signs in with any number and sees its orders, so
    /// never in Production and never where real money is paid, whatever the environment is called.
    /// </summary>
    public bool CanBeShown => !environment.IsProduction() && payments.Value.IsTest;

    /// <summary>Whether the code stands on the page instead of being sent.</summary>
    public async Task<bool> IsShownAsync(CancellationToken ct) =>
        CanBeShown && (_isShown ??= await db.Set<ShopSettings>().AnyAsync(s => s.ShowsLoginCode, ct));

    /// <summary>False where no code would arrive; the site then offers no sign-in.</summary>
    public async Task<bool> WorksAsync(CancellationToken ct) =>
        sms.Value.Provider != SmsOptions.FakeProvider || !string.IsNullOrEmpty(sms.Value.FakeFile) || await IsShownAsync(ct);
}
