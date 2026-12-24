namespace Orak.Modules.Identity.Services;

/// <param name="Id">Of the account.</param>
/// <param name="Name">As displayed.</param>
/// <param name="Mobile">Normalized; also what the owner signs in with. Null when it was freed (<see cref="OwnerMobileService"/>).</param>
/// <param name="LastLoginAt">Null when never signed in.</param>
public sealed record OwnerContact(Guid Id, string Name, string? Mobile, DateTimeOffset? LastLoginAt);
