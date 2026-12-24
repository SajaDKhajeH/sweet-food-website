using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// What of an order is paid later (ADR-0026): of what is sewn to measure a part, of everything else and of the shipping
/// nothing.
/// </summary>
internal static class Deposit
{
    public const int MinPercent = 10;
    public const int MaxPercent = 90;

    /// <summary>Less than this is not worth a second payment, and the gateway may not take it.</summary>
    public const decimal MinRestToman = 10_000;

    /// <param name="lines">The lines of the order: the size, and what the buyer pays for it with every discount.</param>
    /// <param name="percent">Of the shop; null while it takes no deposits.</param>
    /// <returns>In whole Toman; zero when everything is paid at once.</returns>
    public static decimal RestToman(IEnumerable<(string? SizeName, decimal NetToman)> lines, int? percent)
    {
        if (percent is not { } first)
        {
            return 0;
        }

        var sewn = lines.Where(l => l.SizeName == SizeNames.MadeToMeasure).Sum(l => l.NetToman);
        var rest = decimal.Floor(sewn * (100 - first) / 100);
        return rest < MinRestToman ? 0 : rest;
    }

    /// <returns>For one unit in Rial, without a discount.</returns>
    public static decimal ListPriceRial(decimal unitPriceRial, decimal? sewingExtraRial, string? sizeName) =>
        sizeName == SizeNames.MadeToMeasure ? unitPriceRial + (sewingExtraRial ?? 0) : unitPriceRial;
}
