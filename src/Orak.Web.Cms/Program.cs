using Microsoft.Extensions.Options;
using MudBlazor.Services;
using Orak.SharedKernel.Configuration;
using Orak.Web.Cms.Components;
using Orak.Web.Common;

var builder = WebApplication.CreateBuilder(args);

builder.AddOrakDefaults(writesStorage: true);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices();

var app = builder.Build();

app.UseOrakDefaults();

// The CMS owns the media root; Public only reads it and is not ready until it exists.
var storageRoot = app.Services.GetRequiredService<IOptions<StorageOptions>>().Value.Root;
if (!string.IsNullOrWhiteSpace(storageRoot))
{
    Directory.CreateDirectory(Path.GetFullPath(storageRoot, app.Environment.ContentRootPath));
}

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

await app.RunAsync();
