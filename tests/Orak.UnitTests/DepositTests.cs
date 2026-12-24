using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.UnitTests;

/// <summary>The surcharge and the deposit for what is sewn to measure (ADR-0026).</summary>
[Trait("Feature", "F-SHP-54")]
public sealed class DepositTests
{
    private const string Sewn = SizeNames.MadeToMeasure;

    [Fact]
    public void Rest_IsAPartOfWhatIsSewnOnly()
    {
        Deposit.RestToman([(Sewn, 225_000), ("38", 185_000), (null, 50_000)], 40).ShouldBe(135_000);
        Deposit.RestToman([(Sewn, 100_000), (Sewn, 200_000)], 50).ShouldBe(150_000);
        Deposit.RestToman([("38", 185_000)], 40).ShouldBe(0);
        Deposit.RestToman([(Sewn, 225_000)], null).ShouldBe(0);
        Deposit.RestToman([], 40).ShouldBe(0);
    }

    [Theory]
    [InlineData(100_001, 33, 67_000)]
    [InlineData(99_999, 50, 49_999)]
    [InlineData(19_999, 50, 0)]
    [InlineData(20_000, 50, 10_000)]
    [InlineData(11_111, 10, 0)]
    public void Rest_IsInWholeTomanAndWorthASecondPayment(int price, int percent, int rest) =>
        Deposit.RestToman([(Sewn, price)], percent).ShouldBe(rest);

    [Fact]
    public void Surcharge_IsForSewingOnly()
    {
        Deposit.ListPriceRial(1_850_000, 400_000, Sewn).ShouldBe(2_250_000);
        Deposit.ListPriceRial(1_850_000, null, Sewn).ShouldBe(1_850_000);
        Deposit.ListPriceRial(1_850_000, 400_000, "38").ShouldBe(1_850_000);
        Deposit.ListPriceRial(1_850_000, 400_000, null).ShouldBe(1_850_000);
    }

    [Theory]
    [InlineData("\u06F4\u06F0", 40)]
    [InlineData("10", 10)]
    [InlineData("90", 90)]
    [InlineData("9", null)]
    [InlineData("91", null)]
    [InlineData("40.5", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Percent_IsBetweenTenAndNinety(string? typed, int? stored)
    {
        var result = ShopSettingsValidator.Validate(new() { TakesDeposit = true, DepositPercent = typed }, hasSizes: true);

        result.Error?.Code.ShouldBe("shop.settings.deposit_percent_invalid");
        (result.IsSuccess ? result.Value.DepositPercent : null).ShouldBe(stored);
    }

    [Fact]
    public void Percent_CountsOnlyWhileItIsSwitchedOnAndInAShopForClothing()
    {
        var input = new ShopSettingsInput { TakesDeposit = false, DepositPercent = "x", OffersStockAlerts = false };
        var values = ShopSettingsValidator.Validate(input, hasSizes: true).Value;
        (values.DepositPercent, values.OffersStockAlerts).ShouldBe((null, false));

        input.TakesDeposit = true;
        ShopSettingsValidator.Validate(input).Value.DepositPercent.ShouldBeNull();
    }
}
