using Microsoft.Extensions.Options;
using MudBlazor.Services;
using Orak.SharedKernel.Configuration;
using Orak.Web.Cms.Cli;
using Orak.Web.Cms.Components;
using Orak.Web.Common;

// Operator commands are not configuration, so they are kept away from the host builder.
var isCliCommand = CliRunner.IsCliCommand(args);
var builder = WebApplication.CreateBuilder(isCliCommand ? [] : args);

builder.AddOrakDefaults(writesStorage: true);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices();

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
return 0;
