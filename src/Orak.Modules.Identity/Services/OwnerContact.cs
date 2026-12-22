namespace Orak.Modules.Identity.Services;

/// <param name="Name">As displayed.</param>
/// <param name="Mobile">Normalized; also what the owner signs in with.</param>
/// <param name="LastLoginAt">Null when never signed in.</param>
public sealed record OwnerContact(string Name, string Mobile, DateTimeOffset? LastLoginAt);
