namespace Orak.Modules.Platform.Services;

/// <summary>The last line of every site.</summary>
/// <param name="Text">What it says.</param>
/// <param name="Link">Where it leads, an https address; null for nowhere.</param>
public sealed record FooterCredit(string Text, string? Link);
