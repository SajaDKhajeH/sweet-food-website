using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;

namespace Orak.UnitTests;

[Trait("Feature", "F-IDN-01")]
public sealed class MobileUserValidatorTests
{
    private static async Task<bool> Accepts(string userName)
    {
        var user = ApplicationUser.CreateSuperAdmin("09121234567", "Sara");
        user.UserName = userName;

        return (await new MobileUserValidator().ValidateAsync(null!, user)).Succeeded;
    }

    [Fact]
    public async Task Validate_CanonicalMobile_IsAccepted() => (await Accepts("09121234567")).ShouldBeTrue();

    [Theory]
    [InlineData("+989121234567")]
    [InlineData("9121234567")]
    [InlineData("0912 123 4567")]
    [InlineData("02112345678")]
    [InlineData("admin")]
    [InlineData("")]
    public async Task Validate_OtherUserName_IsRejected(string userName) => (await Accepts(userName)).ShouldBeFalse();
}
