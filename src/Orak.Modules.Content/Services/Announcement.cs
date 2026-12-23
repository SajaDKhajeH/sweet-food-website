namespace Orak.Modules.Content.Services;

/// <summary>A line above every page of the site.</summary>
/// <param name="Text">What it says.</param>
/// <param name="Link">Where it leads; null for nowhere.</param>
/// <param name="EndsAt">From then on it is not shown any more; null when it stays.</param>
public sealed record Announcement(string Text, string? Link, DateTimeOffset? EndsAt);
