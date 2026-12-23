using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Time;
using Orak.Web.Common;

namespace Orak.Web.Cms.Export;

/// <summary>Hands out an Excel file of a list or a report (F-SHP-31). For the tenant owner only (SECURITY.md §3).</summary>
internal static class ExportEndpoint
{
    public const string Path = "/shop/export";

    public static void MapExport(this WebApplication app) =>
        app.MapGet($"{Path}/{{file}}", DownloadAsync).RequireAuthorization(Permissions.PolicyFor(Permission.ExportData));

    private static async Task<IResult> DownloadAsync(
        string file,
        HttpContext context,
        ExportSheets sheets,
        ShopExportService exports,
        IStringLocalizer<SharedResource> localizer,
        TimeProvider clock,
        CancellationToken ct)
    {
        if (sheets.Find(file) is not { } read)
        {
            return Results.NotFound();
        }

        var made = await read(context.Request.Query, ct);
        if (made.IsSuccess)
        {
            var recorded = await exports.RecordAsync(file, made.Value.Sum(s => s.Rows.Count), ct);
            if (recorded.IsSuccess)
            {
                // Nobody else on this computer finds it in the cache.
                context.Response.Headers.CacheControl = "private, no-store";
                var day = ExportText.Day(TehranTime.DayOf(clock.GetUtcNow())).Replace('/', '-');
                return Results.File(XlsxWriter.Write(made.Value), XlsxWriter.ContentType, $"{file}-{day}.xlsx");
            }

            return Results.Text(localizer[recorded.Error!.MessageKey], statusCode: StatusCodes.Status403Forbidden);
        }

        return Results.Text(localizer[made.Error!.MessageKey], statusCode: StatusCodes.Status403Forbidden);
    }
}
