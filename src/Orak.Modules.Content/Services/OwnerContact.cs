namespace Orak.Modules.Content.Services;

/// <param name="BusinessName">As on the site.</param>
/// <param name="NotificationMobile">Null when the owner wants no messages. Not for the site.</param>
public sealed record OwnerContact(string BusinessName, string? NotificationMobile);
