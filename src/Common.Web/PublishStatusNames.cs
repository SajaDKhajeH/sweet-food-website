using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Publishing;

namespace Orak.Web.Common;

internal static class PublishStatusNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, PublishStatus status) => status switch
    {
        PublishStatus.Draft => localizer["Publish.Status.Draft"],
        PublishStatus.Published => localizer["Publish.Status.Published"],
        PublishStatus.Archived => localizer["Publish.Status.Archived"],
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "A status without a name."),
    };
}
