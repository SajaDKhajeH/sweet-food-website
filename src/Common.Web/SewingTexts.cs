using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;

namespace Orak.Web.Common;

/// <summary>What the stages of a garment that is sewn to measure are called.</summary>
internal static class SewingTexts
{
    public static string For(IStringLocalizer<SharedResource> localizer, SewingStage stage) => stage switch
    {
        SewingStage.Cutting => localizer["Shop.Sewing.Cutting"],
        SewingStage.Sewing => localizer["Shop.Sewing.Sewing"],
        SewingStage.Fitting => localizer["Shop.Sewing.Fitting"],
        SewingStage.Ready => localizer["Shop.Sewing.Ready"],
        _ => throw Unnamed(stage),
    };

    /// <summary>What the buyer reads: where the garment is, and what there is to do.</summary>
    /// <param name="localizer">Has the texts.</param>
    /// <param name="stage">Null for garments that are at different ones.</param>
    public static string Sentence(IStringLocalizer<SharedResource> localizer, SewingStage? stage) => stage switch
    {
        SewingStage.Cutting => localizer["Public.OrderState.Cutting"],
        SewingStage.Sewing => localizer["Public.OrderState.Sewing"],
        SewingStage.Fitting => localizer["Public.OrderState.Fitting"],
        SewingStage.Ready => localizer["Public.OrderState.SewingReady"],
        null => localizer["Public.OrderState.SewingAll"],
        _ => throw Unnamed(stage),
    };

    private static ArgumentOutOfRangeException Unnamed(SewingStage? stage) => new(nameof(stage), stage, "A stage without a name.");
}
