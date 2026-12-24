var b = WebApplication.CreateBuilder(args);
var app = b.Build();
if (app.Configuration["Fail"] == "1") throw new Exception("no start");
app.UseStaticFiles();
app.MapGet("/", () => Try());
app.MapGet("/peek", (string f) => { try { return File.ReadAllText(f).Length + " READ"; } catch (Exception e) { return "DENIED " + e.GetType().Name; } });
app.Run();
static string Try() { Directory.CreateDirectory("logs"); File.AppendAllText("logs/a-" + Environment.ProcessId + ".json", "x"); return "ok " + Environment.UserName; }
