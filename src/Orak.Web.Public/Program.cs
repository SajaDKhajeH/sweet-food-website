using Orak.Web.Common;
using Orak.Web.Public;
using Orak.Web.Public.Pages;

var builder = WebApplication.CreateBuilder(args);

builder.AddOrakDefaults(writesStorage: false);
// A new address and one to change are the same form.
builder.Services.AddRazorPages(options => options.Conventions.AddPageRoute("/Shop/Account/Address", "/account/addresses/{id:guid}"));
builder.Services.AddPublicRateLimit();
builder.Services.AddScoped<FormTokens>();
builder.Services.AddScoped<CodeCookie>();
builder.Services.AddSingleton<CodeAttempts>();
builder.Services.AddScoped<CurrentSite>();
builder.Services.AddScoped<CurrentBuyer>();
builder.Services.AddScoped<CurrentFavorites>();
builder.Services.AddPageCache();
builder.AddTenantCache();

// Compressing over HTTPS is safe here: no page shows a secret beside something a visitor typed.
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);

var app = builder.Build();

// The largest form is a full cart.
app.UseOrakDefaults(maxRequestBytes: 256 * 1024);
app.UseMiddleware<SecurityHeadersMiddleware>();

// Ahead of the tenant, which may cost a query.
app.UseRateLimiter();
app.UseResponseCompression();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseMiddleware<CanonicalAddressMiddleware>();
app.UseStatusCodePagesWithReExecute(ErrorModel.Path);
app.UseMiddleware<MovedPageMiddleware>();

// After everything that depends on the visitor or the tenant; only pages that ask for it are kept.
app.UseOutputCache();

// Files of the app cost next to nothing.
app.MapStaticAssets().DisableRateLimiting();
app.MapTenantStylesheet();
app.MapSiteIcon();
app.MapVariantLink();
AppIcon.MapAll(app);
app.MapWebManifest();
app.MapSearchEngineFiles();
app.MapDomainProof();
app.MapMedia("public");
app.MapFilms();
app.MapSewingPhotos();
app.MapRazorPages();

await app.RunAsync();
