using Orak.Modules.Shop.Services;

namespace Orak.Modules.Shop.Discounts;

/// <summary>What the goods of a cart cost, with every discount.</summary>
/// <param name="Lines">The cart, with the discounts of its lines.</param>
/// <param name="Discount">Off all of them together; null when there is none.</param>
/// <param name="Code">What the buyer typed; null when nothing was typed.</param>
/// <param name="Offer">What a few more goods would bring.</param>
/// <param name="DepositPercent">Of the shop; null while everything is paid at once.</param>
public sealed record CartPrice(
    IReadOnlyList<ShopCartLine> Lines,
    CartDiscount? Discount = null,
    CartCode? Code = null,
    CartOffer? Offer = null,
    int? DepositPercent = null)
{
    /// <summary>What is paid later, when it is sewn (ADR-0026). The shipping is not in it: it is paid at once.</summary>
    public decimal RestToman { get; } = Deposit.RestToman(
        Lines.Select((l, i) => (l.SizeName, l.TotalToman - (Discount?.Shares[i] ?? 0))), DepositPercent);

    /// <summary>Without any discount.</summary>
    public decimal ListToman { get; } = Lines.Sum(l => l.ListTotalToman);

    /// <summary>With the discounts of the lines only.</summary>
    public decimal LinesToman { get; } = Lines.Sum(l => l.TotalToman);

    /// <summary>What the goods cost in the end.</summary>
    public decimal GoodsToman => LinesToman - (Discount?.AmountToman ?? 0);

    public decimal SavedToman => ListToman - GoodsToman;

    /// <summary>The code makes the shipping free.</summary>
    public bool HasFreeShipping => Code is { IsFreeShipping: true, Problem: CodeProblem.None };
}
