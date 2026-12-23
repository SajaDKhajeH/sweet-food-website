namespace Orak.Modules.Shop.Reports;

/// <summary>Whether buyers come back.</summary>
/// <param name="Range">Its days.</param>
/// <param name="New">Who bought for the first time in these days.</param>
/// <param name="NewToman">What they paid for goods in these days.</param>
/// <param name="Returning">Who had bought before.</param>
/// <param name="ReturningToman">What they paid for goods in these days.</param>
/// <param name="Top">Who bought most in these days.</param>
/// <param name="Unknown">Orders over the counter without a mobile number, which belong to nobody.</param>
/// <param name="Quiet">Now, whatever the range: who has not bought for <see cref="BuyerFileService.QuietAfterDays"/> days.</param>
public sealed record BuyersReport(
    ReportRange Range,
    int New,
    decimal NewToman,
    int Returning,
    decimal ReturningToman,
    IReadOnlyList<BuyerItem> Top,
    int Unknown,
    int Quiet);
