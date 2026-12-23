namespace Orak.Modules.Shop.Reports;

/// <param name="Search">Part of a name, or a whole mobile number.</param>
/// <param name="Sort">What comes first.</param>
/// <param name="OnlyQuiet">Those who have not bought for <see cref="BuyerFileService.QuietAfterDays"/>.</param>
public sealed record BuyerFilter(string? Search = null, BuyerSort Sort = BuyerSort.Latest, bool OnlyQuiet = false);
