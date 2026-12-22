using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Text;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Shared;

internal static class FileSizeText
{
    private const decimal Kilobyte = 1024;
    private const decimal Megabyte = Kilobyte * 1024;

    public static string For(IStringLocalizer<SharedResource> localizer, long bytes) => bytes >= Megabyte
        ? localizer["Cms.Media.Megabytes", PersianNumber.Format(Math.Round(bytes / Megabyte, 1))]
        : localizer["Cms.Media.Kilobytes", PersianNumber.Format(Math.Ceiling(bytes / Kilobyte))];
}
