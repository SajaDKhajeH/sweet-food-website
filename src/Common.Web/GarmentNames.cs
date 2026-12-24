using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;

namespace Orak.Web.Common;

/// <summary>What people read for the measures and facts of a garment.</summary>
internal static class GarmentNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, BodyMeasure measure) => measure switch
    {
        BodyMeasure.Height => localizer["Shop.Measure.Height"],
        BodyMeasure.Bust => localizer["Shop.Measure.Bust"],
        BodyMeasure.Waist => localizer["Shop.Measure.Waist"],
        BodyMeasure.Hip => localizer["Shop.Measure.Hip"],
        BodyMeasure.Shoulder => localizer["Shop.Measure.Shoulder"],
        BodyMeasure.Sleeve => localizer["Shop.Measure.Sleeve"],
        BodyMeasure.Length => localizer["Shop.Measure.Length"],
        BodyMeasure.Inseam => localizer["Shop.Measure.Inseam"],
        _ => throw new ArgumentOutOfRangeException(nameof(measure), measure, "A measure without a name."),
    };

    /// <summary>How to take it with a tape measure.</summary>
    public static string HowTo(IStringLocalizer<SharedResource> localizer, BodyMeasure measure) => measure switch
    {
        BodyMeasure.Height => localizer["Shop.Measure.HeightHow"],
        BodyMeasure.Bust => localizer["Shop.Measure.BustHow"],
        BodyMeasure.Waist => localizer["Shop.Measure.WaistHow"],
        BodyMeasure.Hip => localizer["Shop.Measure.HipHow"],
        BodyMeasure.Shoulder => localizer["Shop.Measure.ShoulderHow"],
        BodyMeasure.Sleeve => localizer["Shop.Measure.SleeveHow"],
        BodyMeasure.Length => localizer["Shop.Measure.LengthHow"],
        BodyMeasure.Inseam => localizer["Shop.Measure.InseamHow"],
        _ => throw new ArgumentOutOfRangeException(nameof(measure), measure, "A measure without instructions."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, GarmentFit fit) => fit switch
    {
        GarmentFit.Slim => localizer["Shop.Fit.Slim"],
        GarmentFit.Regular => localizer["Shop.Fit.Regular"],
        GarmentFit.Loose => localizer["Shop.Fit.Loose"],
        GarmentFit.Oversize => localizer["Shop.Fit.Oversize"],
        _ => throw new ArgumentOutOfRangeException(nameof(fit), fit, "A fit without a name."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, GarmentStretch stretch) => stretch switch
    {
        GarmentStretch.None => localizer["Shop.Stretch.None"],
        GarmentStretch.Slight => localizer["Shop.Stretch.Slight"],
        GarmentStretch.High => localizer["Shop.Stretch.High"],
        _ => throw new ArgumentOutOfRangeException(nameof(stretch), stretch, "A stretch without a name."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, GarmentSheerness sheerness) => sheerness switch
    {
        GarmentSheerness.Opaque => localizer["Shop.Sheerness.Opaque"],
        GarmentSheerness.Slight => localizer["Shop.Sheerness.Slight"],
        GarmentSheerness.Sheer => localizer["Shop.Sheerness.Sheer"],
        _ => throw new ArgumentOutOfRangeException(nameof(sheerness), sheerness, "A sheerness without a name."),
    };

    /// <summary>The measures of a buyer in one line, for the staff and for the buyer to check; null without any.</summary>
    public static string? Of(IStringLocalizer<SharedResource> localizer, MeasureValues measures) => measures.Items.Count == 0
        ? null
        : string.Join(
            localizer["Public.List.Separator"],
            measures.Items.Select(m => localizer["Shop.Measure.Value", For(localizer, m.Key), PersianNumber.Format(m.Value)].Value));
}
