using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Orak.SharedKernel.Entities;

namespace Orak.Modules.Identity.Domain;

/// <summary>
/// An account; <see cref="IdentityUser{TKey}.UserName"/> is the normalized mobile number. Not tenant-owned:
/// the query filter does not apply, so tenant-scoped reads need an explicit <see cref="TenantId"/> predicate.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>, IAuditable
{
    public const int DisplayNameMaxLength = 200;

    // No mobile number starts with a letter, so nobody can type a name that leads here.
    private const char NoMobileMark = 'x';

    private ApplicationUser()
    {
    }

    /// <summary>Null only for a SuperAdmin.</summary>
    public Guid? TenantId { get; private set; }

    /// <summary>False when the number was freed: nobody can sign in, because the name is not a number.</summary>
    public bool HasMobile => UserName?.StartsWith(NoMobileMark) == false;

    public string DisplayName { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    /// <summary>
    /// The password is a temporary one: the CMS allows nothing but changing it (F-IDN-04). Whoever sets this must
    /// also change the security stamp, so that sessions already open are ended.
    /// </summary>
    public bool MustChangePassword { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    internal void RequirePasswordChange() => MustChangePassword = true;

    internal void Rename(string displayName) => DisplayName = displayName;

    /// <summary>
    /// Whoever calls this must also change the security stamp, so that open sessions end and a wrong password counted
    /// at the same moment cannot undo it (SECURITY.md §2).
    /// </summary>
    internal void SetActive(bool isActive) => IsActive = isActive;

    internal void CompletePasswordChange() => MustChangePassword = false;

    /// <returns>A name for an account whose number was freed. The column is unique and as long as a number.</returns>
    internal static string NoMobile() => NoMobileMark + RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz0123456789", 10);

    /// <summary>Stands in where the password hasher needs a user and there is none. Never persisted.</summary>
    internal static ApplicationUser Nobody() => new();

    /// <param name="mobile">Already normalized to <c>09xxxxxxxxx</c>.</param>
    /// <param name="displayName">Already normalized.</param>
    internal static ApplicationUser CreateSuperAdmin(string mobile, string displayName) => new()
    {
        Id = Guid.CreateVersion7(),
        UserName = mobile,
        DisplayName = displayName,
        IsActive = true,
    };

    /// <summary>With a temporary password, so the first login leads to changing it.</summary>
    /// <param name="tenantId">Of the current tenant context.</param>
    /// <param name="mobile">Already normalized to <c>09xxxxxxxxx</c>.</param>
    /// <param name="displayName">Already normalized.</param>
    internal static ApplicationUser CreateForTenant(Guid tenantId, string mobile, string displayName) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = tenantId,
        UserName = mobile,
        DisplayName = displayName,
        IsActive = true,
        MustChangePassword = true,
    };
}
