using System.Net;
using Orak.SharedKernel.Security;

namespace Orak.UnitTests;

[Trait("Feature", "F-IDN-03")]
public sealed class IpHashTests
{
    private const string Salt = "first-salt-0123456789";

    [Fact]
    public void Compute_SameSaltAndAddress_GivesTheSameHash() =>
        IpHash.Compute(Salt, IPAddress.Parse("203.0.113.7"))
            .ShouldBe(IpHash.Compute(Salt, IPAddress.Parse("203.0.113.7")));

    // Computed with another implementation: printf '203.0.113.7' | openssl dgst -sha256 -hmac "$salt"
    [Fact]
    public void Compute_IsTruncatedHmacSha256OfTheAddressUnderTheSalt() =>
        IpHash.Compute(Salt, IPAddress.Parse("203.0.113.7")).ShouldBe("700d9a6d1cb6a4fff78d9a9d66117dd0");

    [Fact]
    public void Compute_OtherSaltOrAddress_GivesAnotherHash()
    {
        var hash = IpHash.Compute(Salt, IPAddress.Parse("203.0.113.7"));

        IpHash.Compute("second-salt-0123456789", IPAddress.Parse("203.0.113.7")).ShouldNotBe(hash);
        IpHash.Compute(Salt, IPAddress.Parse("203.0.113.8")).ShouldNotBe(hash);
    }

    [Theory]
    [InlineData("1.2.3.4")]
    [InlineData("255.255.255.255")]
    [InlineData("2001:db8::1")]
    public void Compute_AnyAddress_IsHexOfFixedLengthWithoutTheAddress(string address)
    {
        var hash = IpHash.Compute(Salt, IPAddress.Parse(address));

        hash.Length.ShouldBe(32);
        hash.ShouldAllBe(c => char.IsAsciiHexDigitLower(c));
        hash.ShouldNotContain(address);
    }

    [Fact]
    public void Compute_Ipv4MappedAddress_HashesAsTheIpv4Address() =>
        IpHash.Compute(Salt, IPAddress.Parse("::ffff:203.0.113.7"))
            .ShouldBe(IpHash.Compute(Salt, IPAddress.Parse("203.0.113.7")));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Compute_WithoutASalt_IsRefused(string salt) =>
        Should.Throw<ArgumentException>(() => IpHash.Compute(salt, IPAddress.Loopback));

    // Everybody with IPv6 has such a network, and with it more addresses than any limit could count.
    [Fact]
    public void Compute_Ipv6Addresses_CountAsTheirNetwork()
    {
        var hash = IpHash.Compute(Salt, IPAddress.Parse("2001:db8:1:2::1"));

        IpHash.Compute(Salt, IPAddress.Parse("2001:db8:1:2:ffff:1:2:3")).ShouldBe(hash);
        IpHash.Compute(Salt, IPAddress.Parse("2001:db8:1:3::1")).ShouldNotBe(hash);
    }
}
