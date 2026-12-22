using Orak.Modules.Platform.Domain;

namespace Orak.UnitTests;

[Trait("Feature", "F-DOM-01")]
public sealed class HostNameTests
{
    [Theory]
    [InlineData("sweet.orak.localhost", "sweet.orak.localhost")]
    [InlineData("  Shop.Example.IR ", "shop.example.ir")]
    [InlineData("example.ir.", "example.ir")]
    [InlineData("example.ir:8080", "example.ir")]
    [InlineData("example.ir.:443", "example.ir")]
    [InlineData("b\u00FCcher.example", "xn--bcher-kva.example")]
    [InlineData("XN--BCHER-KVA.example", "xn--bcher-kva.example")]
    [InlineData("\u067E\u0627\u0631\u0686\u0647.example", "xn--mgbu0e1kob.example")]
    public void Normalize_ValidHost_GivesOneSpelling(string input, string expected) =>
        HostName.Normalize(input).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("127.0.0.1:5000")]
    [InlineData("[::1]:5000")]
    [InlineData("a..b")]
    [InlineData(".example.ir")]
    [InlineData("example.ir..")]
    [InlineData("exa mple.ir")]
    [InlineData("example.ir/path")]
    [InlineData("under_score.ir")]
    [InlineData("-a.example.ir")]
    public void Normalize_NotATenantHost_IsNull(string? input) => HostName.Normalize(input).ShouldBeNull();

    [Fact]
    public void Normalize_OverlongLabelOrName_IsNull()
    {
        HostName.Normalize(new string('a', 64) + ".ir").ShouldBeNull();
        HostName.Normalize(string.Join('.', Enumerable.Repeat(new string('a', 60), 5))).ShouldBeNull();
    }
}
