namespace Orak.Modules.Identity.Services;

/// <param name="IsOwner">Owners are listed only; everybody else is a <c>TenantEditor</c>.</param>
/// <param name="HasTemporaryPassword">They have not signed in with it and replaced it yet.</param>
public sealed record TenantUserItem(
    Guid Id,
    string Name,
    string Mobile,
    bool IsOwner,
    bool IsActive,
    bool HasTemporaryPassword,
    DateTimeOffset? LastLoginAt);
