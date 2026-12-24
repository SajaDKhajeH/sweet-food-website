using Orak.SharedKernel.Authorization;

namespace Orak.Web.Cms.Help;

/// <summary>The answer to one question of a shop owner (PANEL-HELP-PLAN.md §6).</summary>
/// <param name="Title">The question, as the owner would ask it.</param>
/// <param name="Permission">What the work needs; null for everybody who can open the panel.</param>
/// <param name="Href">The page of the work. Where that page does not exist, neither does the topic.</param>
/// <param name="Needs">Another address that has to exist; for a shared page whose work reads differently in each kind of site.</param>
/// <param name="Page">The resource key of what that page is called.</param>
/// <param name="Words">What else people type when they look for it.</param>
public sealed record HelpTopic(
    string Title,
    Permission? Permission,
    string Href,
    string? Needs,
    string Page,
    IReadOnlyList<string> Words,
    IReadOnlyList<HelpStep> Steps,
    IReadOnlyList<HelpNote> Notes)
{
    /// <summary>Its name in addresses, which is the name of its file.</summary>
    public string Slug { get; init; } = string.Empty;
}
