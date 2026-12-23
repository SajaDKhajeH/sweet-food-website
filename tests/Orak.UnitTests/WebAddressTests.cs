using Orak.SharedKernel.Text;

namespace Orak.UnitTests;

[Trait("Feature", "F-PLT-14")]
public sealed class WebAddressTests
{
    [Theory]
    [InlineData("https://example.ir", true)]
    [InlineData("HTTPS://example.ir/a?b=c#d", true)]
    [InlineData("http://example.ir", false)]
    [InlineData("https://", false)]
    [InlineData("https:example.ir", false)]
    [InlineData("https://user:secret@example.ir", false)]
    [InlineData("https://example.ir/a b", false)]
    [InlineData("https://example.ir\\a", false)]
    [InlineData("java\tscript:alert(1)", false)]
    [InlineData("javascript:alert(1)//https://example.ir", false)]
    [InlineData("//example.ir", false)]
    [InlineData("/shop", false)]
    [InlineData("example.ir", false)]
    [InlineData("", false)]
    public void IsHttps_OnlyForAPageElsewhere(string address, bool expected) => WebAddress.IsHttps(address).ShouldBe(expected);

    [Theory]
    [InlineData("/", true)]
    [InlineData("/p/about?x=1", true)]
    [InlineData("//example.ir", false)]
    [InlineData("/\\example.ir", false)]
    [InlineData("/a b", false)]
    [InlineData("shop", false)]
    [InlineData("https://example.ir", false)]
    [InlineData("", false)]
    public void IsLocalPath_OnlyForAPageOfTheSite(string address, bool expected) => WebAddress.IsLocalPath(address).ShouldBe(expected);
}
