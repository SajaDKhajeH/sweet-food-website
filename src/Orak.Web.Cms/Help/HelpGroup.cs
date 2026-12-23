namespace Orak.Web.Cms.Help;

/// <summary>Topics that stand together in the list of all.</summary>
public sealed record HelpGroup(string Title, IReadOnlyList<HelpTopic> Topics);
