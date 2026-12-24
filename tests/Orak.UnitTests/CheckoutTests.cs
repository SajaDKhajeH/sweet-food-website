using System.Globalization;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-06")]
public sealed class CheckoutTests
{
    [Theory]
    [InlineData("185000:2.5", 45_000, 4_625_000, 5_075_000)]
    [InlineData("185000:0.75", 0, 1_387_500, 1_387_500)]
    [InlineData("99999:0.33 99999:0.33", 0, 660_000, 660_000)]
    [InlineData("3:0.5 7:0.25 1000000:1", 1, 10_000_040, 10_000_050)]
    public void Total_IsTheSumOfTheRoundedLines(string lines, decimal shippingToman, decimal itemsRial, decimal totalRial)
    {
        var order = Order.Place(
            Guid.NewGuid(),
            "SH-1",
            "token",
            new OrderRecipient("a", "09121234567", "b", "c", "d", "1234567890", null),
            new ShippingMethodValues("Post", null, shippingToman * 10, IsPaidToCarrier: false, IsActive: true),
            lines.Split(' ').Select((text, index) =>
            {
                var parts = text.Split(':').Select(p => decimal.Parse(p, CultureInfo.InvariantCulture)).ToArray();
                return OrderLine.Of(
                    index + 1, Guid.Empty, Guid.Empty, "x", null, null, SaleUnit.Metre, parts[0] * 10, parts[1],
                    SaleQuantity.TotalToman(parts[0], parts[1]) * 10);
            }),
            DateTimeOffset.UnixEpoch,
            ipHash: null,
            buyerId: null);

        (order.ItemsTotalRial, order.TotalRial).ShouldBe((itemsRial, totalRial));
        order.Status.ShouldBe(OrderStatus.PendingPayment);
    }

    [Fact]
    public void ReferenceCode_HasTheDayOfTehranAndNoAmbiguousCharacters()
    {
        // Half past midnight in Tehran is still the day before in UTC.
        var day = TehranTime.DayOf(new DateTimeOffset(2026, 12, 21, 21, 0, 0, TimeSpan.Zero));

        var codes = Enumerable.Range(0, 200).Select(_ => ReferenceCode.Create("SH", day)).ToList();

        codes.ShouldAllBe(c => c.StartsWith("SH-261222-", StringComparison.Ordinal) && c.Length == 14);
        codes.ShouldAllBe(c => c.Substring(10).IndexOfAny("01ILO".ToCharArray()) < 0);
        codes.Distinct().Count().ShouldBeGreaterThan(190);
    }

    [Theory]
    [InlineData("/order/0123456789abcdef", "/order/***")]
    [InlineData("/Order/abc/pay", "/Order/***/pay")]
    [InlineData("/shop/p/order", "/shop/p/order")]
    [InlineData("/order/", "/order/")]
    [InlineData("/v/0123456789abcdef", "/v/***")]
    [InlineData("/v/0123456789abcdef/film/abc", "/v/***/film/abc")]
    [InlineData("/videos", "/videos")]
    public void OrderLink_IsHiddenInLogs(string path, string expected) =>
        LogRedaction.MaskSecretLinks(path).ShouldBe(expected);
}
