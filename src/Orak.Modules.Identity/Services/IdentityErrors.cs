using Orak.SharedKernel.Results;

namespace Orak.Modules.Identity.Services;

internal static class IdentityErrors
{
    public static readonly Error MobileInvalid = new Error("identity.user.mobile_invalid", "Identity.User.MobileInvalid");

    public static readonly Error MobileTaken = new Error("identity.user.mobile_taken", "Identity.User.MobileTaken");

    public static readonly Error NameRequired = new Error("identity.user.name_required", "Identity.User.NameRequired");

    public static readonly Error NameTooLong = new Error("identity.user.name_too_long", "Identity.User.NameTooLong");

    public static readonly Error CreateFailed = new Error("identity.user.create_failed", "Identity.User.CreateFailed");

    public static readonly Error PasswordTooShort = new Error("identity.password.too_short", "Identity.Password.TooShort");

    public static readonly Error PasswordTooLong = new Error("identity.password.too_long", "Identity.Password.TooLong");

    public static readonly Error PasswordTooCommon = new Error("identity.password.too_common", "Identity.Password.TooCommon");

    public static readonly Error PasswordMatchesIdentity =
        new Error("identity.password.matches_identity", "Identity.Password.MatchesIdentity");

    // The one answer to every failed login, so that it says nothing about the account.
    public static readonly Error LoginInvalid = new Error("identity.login.invalid", "Identity.Login.Invalid");
}
