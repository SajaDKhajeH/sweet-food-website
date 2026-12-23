namespace Orak.Modules.Shop.Services;

/// <summary>What the page that asks for the code shows.</summary>
/// <param name="Mobile">Where the code went.</param>
/// <param name="CodeTimeLeft">Zero once the code is over.</param>
/// <param name="ShownCode">The code itself, on a test site that shows it; otherwise null.</param>
public sealed record BuyerLoginState(string Mobile, TimeSpan CodeTimeLeft, string? ShownCode)
{
    /// <summary>The secret stays out of logs.</summary>
    public override string ToString() => nameof(BuyerLoginState);
}
