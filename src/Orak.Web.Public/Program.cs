using Orak.Web.Common;

var builder = WebApplication.CreateBuilder(args);

builder.AddOrakDefaults(writesStorage: false);
builder.Services.AddRazorPages();

var app = builder.Build();

app.UseOrakDefaults();
app.MapStaticAssets();
app.MapRazorPages();

await app.RunAsync();
