namespace Orak.Web.Cms.Help;

/// <summary>What the help button shows on a page of the panel.</summary>
/// <param name="Path">Also for the pages below it; <c>*</c> stands for one segment.</param>
/// <param name="Name">The resource key of what the page is called.</param>
/// <param name="Intro">What the page is for.</param>
/// <param name="Topics">The names of the topics, the most needed one first.</param>
/// <param name="IntroWithoutFabric">Like that of a <see cref="HelpStep"/>.</param>
/// <param name="IntroForClothing">Like that of a <see cref="HelpStep"/>.</param>
public sealed record HelpPage(
    string Path, string Name, string Intro, IReadOnlyList<string> Topics, string? IntroWithoutFabric = null, string? IntroForClothing = null);
