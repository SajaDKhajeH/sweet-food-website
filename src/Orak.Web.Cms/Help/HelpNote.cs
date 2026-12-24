namespace Orak.Web.Cms.Help;

/// <summary>What to do when it did not work.</summary>
/// <param name="When">The problem, as a question.</param>
/// <param name="Text">Written like that of a <see cref="HelpStep"/>.</param>
/// <param name="WithoutFabric">Like that of a <see cref="HelpStep"/>.</param>
/// <param name="ForClothing">Like that of a <see cref="HelpStep"/>.</param>
public sealed record HelpNote(string When, string Text, string? WithoutFabric = null, string? ForClothing = null);
