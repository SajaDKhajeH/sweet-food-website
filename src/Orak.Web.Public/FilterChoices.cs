namespace Orak.Web.Public;

/// <summary>Choices of the filter form, of which any number can be ticked.</summary>
/// <param name="Name">Of the field.</param>
/// <param name="Title">Above them.</param>
/// <param name="MoreText">Opens those that are not shown at once.</param>
/// <param name="All">The most useful first.</param>
internal sealed record FilterChoices(string Name, string Title, string MoreText, IReadOnlyList<FilterChoice> All)
{
    private const int AtOnce = 8;

    /// <summary>Two more take no more room than the line that would hide them.</summary>
    private const int Spare = 2;

    public IReadOnlyList<FilterChoice> First => All.Count <= AtOnce + Spare ? All : [.. All.Take(AtOnce)];

    public IReadOnlyList<FilterChoice> Rest => [.. All.Skip(First.Count)];
}

/// <param name="Value">In the address.</param>
/// <param name="Text">What the visitor reads, with its digits as they are to be shown.</param>
/// <param name="Hex">Of a colour; null for one without a code.</param>
/// <param name="IsChosen">Whether it is ticked.</param>
internal sealed record FilterChoice(string Value, string Text, string? Hex, bool IsChosen);
