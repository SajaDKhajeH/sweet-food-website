using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.SharedKernel.Text;

namespace Orak.UnitTests;

[Trait("Feature", "F-IDN-01")]
public sealed class PasswordPolicyTests
{
    private const string Mobile = "09121234567";

    // Persian letters written as escapes: a first name, a space and a family name.
    private const string PersianName = "مریم کریمی";
    private const string PersianNameWithArabicLetters = "مريم كريمي";

    private static async Task<string?> ErrorFor(string password, string displayName = "Sara Ahmadi")
    {
        var user = ApplicationUser.CreateSuperAdmin(Mobile, displayName);

        // The rules need nothing from the user manager.
        var result = await new PasswordPolicyValidator().ValidateAsync(null!, user, password);

        return result.Errors.SingleOrDefault()?.Code;
    }

    [Theory]
    [InlineData("1234567890")]
    [InlineData("qwertyuiop")]
    [InlineData("QwertyUiop")]
    public async Task Validate_CommonPassword_IsRejected(string password) =>
        (await ErrorFor(password)).ShouldBe("identity.password.too_common");

    [Fact]
    public async Task Validate_CommonPasswordInPersianDigits_IsRejected() =>
        (await ErrorFor(FaDigits.ToPersian("1234567890"))).ShouldBe("identity.password.too_common");

    [Theory]
    [InlineData(Mobile)]
    [InlineData("+989121234567")]
    [InlineData("00989121234567")]
    [InlineData("9121234567")]
    [InlineData("0912 123 4567")]
    public async Task Validate_OwnMobile_IsRejected(string password) =>
        (await ErrorFor(password)).ShouldBe("identity.password.matches_identity");

    [Fact]
    public async Task Validate_OwnMobileInPersianDigits_IsRejected() =>
        (await ErrorFor(FaDigits.ToPersian(Mobile))).ShouldBe("identity.password.matches_identity");

    [Theory]
    [InlineData("Sara Ahmadi", "sara ahmadi")]
    [InlineData(PersianName, PersianNameWithArabicLetters)]
    public async Task Validate_OwnDisplayName_IsRejected(string displayName, string password) =>
        (await ErrorFor(password, displayName)).ShouldBe("identity.password.matches_identity");

    [Theory]
    [InlineData("vlqzkhtwpm")]
    [InlineData("09351112233")]
    public async Task Validate_UncommonPassword_IsAccepted(string password) =>
        (await ErrorFor(password)).ShouldBeNull();

    [Fact]
    [Trait("Feature", "F-IDN-02")]
    public async Task Validate_PasswordOverTheCap_IsRejected()
    {
        (await ErrorFor(new string('v', 129))).ShouldBe("identity.password.too_long");
        (await ErrorFor(new string('v', 128))).ShouldBeNull();
    }

    [Fact]
    public void CommonPasswords_EmbeddedList_IsLoaded() => CommonPasswords.Count.ShouldBeGreaterThan(1000);
}
