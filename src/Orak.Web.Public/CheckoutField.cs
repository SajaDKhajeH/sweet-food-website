namespace Orak.Web.Public;

/// <summary>A field of the checkout.</summary>
/// <param name="Name">The property of the input.</param>
/// <param name="Label">What the buyer reads.</param>
/// <param name="Value">What was typed.</param>
/// <param name="Error">What is wrong with it, or null.</param>
/// <param name="MaxLength">Of the text.</param>
/// <param name="Autocomplete">The kind of data, for the browser.</param>
/// <param name="InputMode">The keyboard of a phone.</param>
/// <param name="Rows">More than one makes it a text area.</param>
/// <param name="IsRequired">Shown to the browser too.</param>
/// <param name="Options">Makes it a list to choose from.</param>
/// <param name="Hint">What to write there, where that is often done wrong.</param>
internal sealed record CheckoutField(
    string Name,
    string Label,
    string? Value,
    string? Error,
    int MaxLength,
    string Autocomplete,
    string InputMode = "text",
    int Rows = 1,
    bool IsRequired = true,
    IReadOnlyList<string>? Options = null,
    string? Hint = null)
{
    /// <summary>The page goes to this field.</summary>
    public bool HasFocus { get; init; }

    public string Id => $"checkout-{Name.ToLowerInvariant()}";
}
