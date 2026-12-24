namespace Orak.Modules.Studio.Services;

/// <summary>A number the studio is proud of, such as "12 years of work". Stored as JSON.</summary>
/// <param name="Number">As it is shown.</param>
/// <param name="Label">What it counts.</param>
public sealed record StudioFigure(string Number, string Label);
