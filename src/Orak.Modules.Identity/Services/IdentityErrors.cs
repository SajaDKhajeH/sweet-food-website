using Microsoft.AspNetCore.Identity;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Identity.Services;

internal static class IdentityErrors
{
    public static readonly Error MobileInvalid = new Error("identity.user.mobile_invalid", "Identity.User.MobileInvalid");

    public static readonly Error MobileTaken = new Error("identity.user.mobile_taken", "Identity.User.MobileTaken");

    public static readonly Error OwnerNotFound = new Error("identity.user.owner_not_found", "Identity.User.OwnerNotFound");

    public static readonly Error UserNotFound = new Error("identity.user.not_found", "Identity.User.NotFound");

    public static readonly Error NameRequired = new Error("identity.user.name_required", "Identity.User.NameRequired");

    public static readonly Error NameTooLong = new Error("identity.user.name_too_long", "Identity.User.NameTooLong");

    public static readonly Error CreateFailed = new Error("identity.user.create_failed", "Identity.User.CreateFailed");

    public static readonly Error PasswordTooShort = new Error("identity.password.too_short", "Identity.Password.TooShort");

    public static readonly Error PasswordTooLong = new Error("identity.password.too_long", "Identity.Password.TooLong");

    public static readonly Error PasswordTooCommon = new Error("identity.password.too_common", "Identity.Password.TooCommon");

    public static readonly Error PasswordMatchesIdentity =
        new Error("identity.password.matches_identity", "Identity.Password.MatchesIdentity");

    public static readonly Error PasswordSameAsTemporary =
        new Error("identity.password.same_as_temporary", "Identity.Password.SameAsTemporary");

    public static readonly Error PasswordCurrentWrong =
        new Error("identity.password.current_wrong", "Identity.Password.CurrentWrong");

    public static readonly Error PasswordChangeRefused =
        new Error("identity.password.change_refused", "Identity.Password.ChangeRefused");

    public static readonly Error PasswordChangeFailed =
        new Error("identity.password.change_failed", "Identity.Password.ChangeFailed");

    // The one answer to every failed login, so that it says nothing about the account.
    public static readonly Error LoginInvalid = new Error("identity.login.invalid", "Identity.Login.Invalid");

    public static readonly Error AccessDenied = new Error("identity.access.denied", "Cms.Access.Denied");

    /// <summary>The first error of a failed Identity operation, or <paramref name="otherwise"/> if it has no own one.</summary>
    public static Error From(IdentityResult result, Error otherwise) => result.Errors.First().Code switch
    {
        nameof(IdentityErrorDescriber.DuplicateUserName) => MobileTaken,
        nameof(IdentityErrorDescriber.InvalidUserName) => MobileInvalid,
        nameof(IdentityErrorDescriber.PasswordMismatch) => PasswordCurrentWrong,
        nameof(IdentityErrorDescriber.PasswordTooShort) or
        nameof(IdentityErrorDescriber.PasswordRequiresUniqueChars) => PasswordTooShort,
        var code when code == MobileInvalid.Code => MobileInvalid,
        var code when code == PasswordTooLong.Code => PasswordTooLong,
        var code when code == PasswordTooCommon.Code => PasswordTooCommon,
        var code when code == PasswordMatchesIdentity.Code => PasswordMatchesIdentity,
        _ => otherwise,
    };
}
