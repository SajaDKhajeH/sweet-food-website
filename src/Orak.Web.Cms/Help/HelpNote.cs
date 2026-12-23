namespace Orak.Web.Cms.Help;

/// <summary>What to do when it did not work.</summary>
/// <param name="When">The problem, as a question.</param>
/// <param name="Text">Written like that of a <see cref="HelpStep"/>.</param>
public sealed record HelpNote(string When, string Text);
