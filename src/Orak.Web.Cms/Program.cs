using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MudBlazor.Services;
using Orak.Modules.Identity;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Configuration;
using Orak.Web.Cms;
using Orak.Web.Cms.Cli;
using Orak.Web.Cms.Components;
using Orak.Web.Common;

// Operator commands are not configuration, so they are kept away from the host builder.
var isCliCommand = CliRunner.IsCliCommand(args);
var builder = WebApplication.CreateBuilder(isCliCommand ? [] : args);

builder.AddOrakDefaults(writesStorage: true);
builder.Services.AddIdentitySignIn();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddLoginRateLimit();

// CMS cookies are __Host-, Secure, HttpOnly and SameSite=Lax (ADR-0004).
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "__Host-orak.antiforgery";
    options.Cookie.Path = "/";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddScoped<CircuitHandler, TenantCircuitHandler>();
builder.Services.AddScoped<CmsRoutes>();
builder.Services.AddMudServices();
builder.Services.AddSingleton<PaymentWorkerHeartbeat>();
builder.Services.AddHealthChecks().AddCheck<PaymentWorkerHeartbeat>("payments", tags: [OrakHostExtensions.ReadyTag]);
builder.Services.AddHostedService<PaymentReconciliationWorker>();
builder.Services.AddHostedService<OutboxWorker>();
builder.Services.AddHostedService<OutboxCleanupWorker>();
builder.Services.AddHostedService<MediaCleanupWorker>();
builder.Services.AddHostedService<CacheInvalidationCleanupJob>();

var app = builder.Build();

if (isCliCommand)
{
    // The server is never started; disposing the app flushes the logs.
    await using (app)
    {
        return await CliRunner.RunFromConsoleAsync(app.Services, args);
    }
}

app.UseOrakDefaults();
app.UseMiddleware<SecurityHeadersMiddleware>();

// Ahead of authentication and antiforgery, so that a refused request costs next to nothing.
app.UseRateLimiter();

// The CMS owns the media root; Public only reads it and is not ready until it exists.
var storageRoot = app.Services.GetRequiredService<IOptions<StorageOptions>>().Value.Root;
if (!string.IsNullOrWhiteSpace(storageRoot))
{
    Directory.CreateDirectory(storageRoot);
}

// Secure is added here: AntiforgeryOptions would instead refuse every request that arrives as plain HTTP.
app.UseCookiePolicy(new CookiePolicyOptions { Secure = CookieSecurePolicy.Always });
app.UseAuthentication();
app.UseMiddleware<SuperAdminAddressGate>();
app.UseMiddleware<PasswordChangeGate>();
app.UseAuthorization();
app.UseMiddleware<TenantContextMiddleware>();
app.UseAntiforgery();

// The pages the gate allows need their style sheets and scripts.
app.MapStaticAssets().WithMetadata(new AllowBeforePasswordChangeAttribute());
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.MapMedia("private").RequireAuthorization(Policies.RequireTenantStaff);

// POST only, and the token is checked here: an endpoint without form parameters gets no automatic check.
app.MapPost("/account/logout", async (HttpContext context, IAntiforgery antiforgery) =>
{
    try
    {
        await antiforgery.ValidateRequestAsync(context);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.BadRequest();
    }

    await context.SignOutAsync(IdentityConstants.ApplicationScheme);
    return Results.LocalRedirect("/account/login");
}).WithMetadata(new AllowBeforePasswordChangeAttribute());

await app.RunAsync();
return 0;
