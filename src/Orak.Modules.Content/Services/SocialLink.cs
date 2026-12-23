namespace Orak.Modules.Content.Services;

/// <param name="Network">Where the account is.</param>
/// <param name="Url">Canonical, on the host of the network.</param>
/// <param name="IconMediaId">An image of the media module instead of the logo of the network.</param>
public sealed record SocialLink(SocialNetwork Network, string Url, Guid? IconMediaId = null);
