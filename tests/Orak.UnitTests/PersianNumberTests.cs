using System.Globalization;
using Orak.SharedKernel.Text;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-02")]
public sealed class PersianNumberTests
{
    [Theory]
    [InlineData("12.5", "12.5")]
    [InlineData("۱۲٫۵", "12.5")]
    [InlineData("١٢٫٥", "12.5")]
    [InlineData(" ۰ ", "0")]
    [InlineData("185000", "185000")]
    [InlineData("۱۸۵٬۰۰۰", "185000")]
    [InlineData("1,185,000.25", "1185000.25")]
    public void TryParse_WhatPeopleType_IsRead(string input, string expected)
    {
        PersianNumber.TryParse(input, out var value).ShouldBeTrue();
        value.ShouldBe(decimal.Parse(expected, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("1,5")]
    [InlineData("1/5")]
    [InlineData("1.")]
    [InlineData(".5")]
    [InlineData("1.2.3")]
    [InlineData("1e3")]
    [InlineData("۱۲ متر")]
    [InlineData("999999999999999999999999999999999999")]
    public void TryParse_AnythingElse_IsRefused(string? input) =>
        PersianNumber.TryParse(input, out _).ShouldBeFalse();

    [Theory]
    [InlineData("0", "۰")]
    [InlineData("0.50", "۰٫۵")]
    [InlineData("1185000", "۱٬۱۸۵٬۰۰۰")]
    [InlineData("1234.25", "۱٬۲۳۴٫۲۵")]
    public void Format_GivesWhatTryParseReads(string value, string expected)
    {
        var number = decimal.Parse(value, CultureInfo.InvariantCulture);

        PersianNumber.Format(number).ShouldBe(expected);
        PersianNumber.TryParse(expected, out var read).ShouldBeTrue();
        read.ShouldBe(number);
    }
}
