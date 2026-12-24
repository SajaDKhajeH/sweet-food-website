using Microsoft.AspNetCore.Identity;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Identity.Services;

internal static class IdentityErrors
{
    public static readonly Error MobileInvalid = new Error("identity.user.mobile_invalid", "Identity.User.MobileInvalid");

    public static readonly Error MobileTaken = new Error("identity.user.mobile_taken", "Identity.User.MobileTaken");

    public static readonly Error MobileSame = new Error("identity.user.mobile_same", "Identity.User.MobileSame");

    public static readonly Error SiteNotArchived = new Error("identity.user.site_not_archived", "Identity.User.SiteNotArchived");

    public static readonly Error OwnerNotFound = new Error("identity.user.owner_not_found", "Identity.User.OwnerNotFound");

    public static readonly Error SuperAdminNotFound =
        new Error("identity.user.superadmin_not_found", "Identity.User.SuperAdminNotFound");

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

    public static readonly Error PasswordSameAsCurrent =
        new Error("identity.password.same_as_current", "Identity.Password.SameAsCurrent");

    public static readonly Error StaffNotFound = new Error("identity.user.staff_not_found", "Identity.User.StaffNotFound");

    // An owner is never deactivated or reset by a tenant, so a tenant always keeps one (DOMAIN-MODEL.md §3.1).
    public static readonly Error OwnerProtected = new Error("identity.user.owner_protected", "Identity.User.OwnerProtected");

    public static readonly Error UserLimitReached = new Error("identity.user.limit_reached", "Identity.User.LimitReached");

    public static readonly Error ChangeConflict = new Error("identity.user.conflict", "Identity.User.Conflict");

    public static readonly Error SessionOver = new Error("identity.account.session_over", "Identity.Account.SessionOver");

    public static readonly Error ResetTooOften = new Error("identity.reset.too_often", "Identity.Reset.TooOften");

    // Wrong, too late or tried too often: one answer, also for a number without an account.
    public static readonly Error ResetCodeInvalid = new Error("identity.reset.code_invalid", "Identity.Reset.CodeInvalid");

    public static readonly Error ResetOver = new Error("identity.reset.over", "Identity.Reset.Over");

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
