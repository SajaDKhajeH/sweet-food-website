using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <param name="Garments">With at least one step each.</param>
/// <param name="AccessToken">Of the order, for the photos.</param>
/// <param name="IsUnderWay">The garments are still with the shop, so there is something to come.</param>
internal sealed record SewingModel(IReadOnlyList<BuyerSewing> Garments, string AccessToken, bool IsUnderWay)
{
    /// <summary>The way of a garment, without a stage the shop left out: the buyer would wait for it.</summary>
    public static IEnumerable<(SewingStage Stage, BuyerSewingStep? Step)> WayOf(BuyerSewing garment) =>
        from stage in Enum.GetValues<SewingStage>()
        let step = garment.Steps.FirstOrDefault(s => s.Stage == stage)
        where step is not null || stage > garment.Steps[0].Stage
        select (stage, step);
}
