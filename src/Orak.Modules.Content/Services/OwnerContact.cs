namespace Orak.Modules.Content.Services;

/// <param name="BusinessName">As on the site.</param>
/// <param name="NotificationMobiles">All that get the messages for the owner, each once; empty when none are wanted. Not for the site.</param>
public sealed record OwnerContact(string BusinessName, IReadOnlyList<string> NotificationMobiles);
