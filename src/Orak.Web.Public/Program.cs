using Orak.Web.Common;
using Orak.Web.Public;
using Orak.Web.Public.Pages;

var builder = WebApplication.CreateBuilder(args);

builder.AddOrakDefaults(writesStorage: false);
builder.Services.AddRazorPages();

var app = builder.Build();

app.UseOrakDefaults();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseMiddleware<CanonicalAddressMiddleware>();
app.UseStatusCodePagesWithReExecute(ErrorModel.Path);
app.MapStaticAssets();
app.MapTenantStylesheet();
app.MapMedia("public");
app.MapRazorPages();

await app.RunAsync();
