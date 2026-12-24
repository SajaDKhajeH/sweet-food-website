using System.Security.Claims;
using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Text;
using Orak.Web.Common;

namespace Orak.Web.Cms.Help;

/// <summary>
/// The help for one user of one tenant: nobody is told how to do what they may not do, or what their site does not have.
/// This hides texts and protects nothing; the pages and services check for themselves.
/// </summary>
internal sealed class HelpLibrary(CmsRoutes routes, IStringLocalizer<SharedResource> localizer)
{
    // Shorter ones would fit the beginning of too many others.
    private const int ShortestStem = 3;

    /// <summary>The end of the name of a picture that has no fabric in it.</summary>
    internal const string GeneralPicture = "-general";

    /// <summary>The end of the name of a picture that shows clothes.</summary>
    internal const string ClothingPicture = "-clothing";

    public IReadOnlyList<HelpGroup> GroupsFor(ClaimsPrincipal user) =>
    [
        .. HelpCatalog.Groups
            .Select(g => g with { Topics = [.. g.Topics.Where(t => IsFor(t, user)).Select(InWordsOfTheShop)] })
            .Where(g => g.Topics.Count > 0),
    ];

    /// <returns>Null also for a topic that is not for this user.</returns>
    public HelpTopic? Find(string? slug, ClaimsPrincipal user) =>
        slug is not null && HelpCatalog.Topics.TryGetValue(slug, out var topic) && IsFor(topic, user) ? InWordsOfTheShop(topic) : null;

    public string IntroOf(HelpPage page) => InWordsOfTheShop(page.Intro, page.IntroWithoutFabric, page.IntroForClothing);

    public IReadOnlyList<HelpTopic> TopicsOf(HelpPage page, ClaimsPrincipal user) =>
        [.. page.Topics.Select(slug => Find(slug, user)).OfType<HelpTopic>()];

    /// <returns>The best answers first; those that know every word, or else those that know at least one.</returns>
    public IReadOnlyList<HelpTopic> Search(string? typed, ClaimsPrincipal user)
    {
        var ignored = HelpCatalog.IgnoredWords.SelectMany(Words).ToHashSet(StringComparer.Ordinal);
        var all = Words(typed).Distinct().ToList();
        var words = all.Where(w => !ignored.Contains(w)).ToList();
        if (words.Count == 0)
        {
            words = all;
        }

        var found = GroupsFor(user).SelectMany(g => g.Topics)
            .Select(topic => (Topic: topic, Points: words.ConvertAll(PointsIn(topic))))
            .Where(f => f.Points.Exists(p => p > 0))
            .OrderByDescending(f => f.Points.Count(p => p > 0))
            .ThenByDescending(f => f.Points.Sum())
            .ToList();
        var complete = found.FindAll(f => f.Points.TrueForAll(p => p > 0));
        return [.. (complete.Count > 0 ? complete : found).Select(f => f.Topic)];
    }

    // A word in the question counts more than one somewhere in the answer.
    private Converter<string, int> PointsIn(HelpTopic topic)
    {
        var title = Words(topic.Title).ToList();
        var also = topic.Words.SelectMany(Words).ToList();
        var text = topic.Steps.Select(s => s.Text).Concat(topic.Notes.SelectMany(n => new[] { n.When, n.Text }))
            .SelectMany(t => HelpText.Parts(t, localizer)).SelectMany(p => Words(p.Text)).ToList();
        return word =>
            title.Exists(w => IsAlike(w, word)) ? 4
            : also.Exists(w => IsAlike(w, word)) ? 3
            : text.Exists(w => IsAlike(w, word)) ? 1 : 0;
    }

    // Persian adds its endings behind a word, so one of the two begins with the other.
    private static bool IsAlike(string known, string typed) =>
        known == typed
        || (typed.Length >= ShortestStem && known.StartsWith(typed, StringComparison.Ordinal))
        || (known.Length >= ShortestStem && typed.StartsWith(known, StringComparison.Ordinal));

    private static IEnumerable<string> Words(string? text) =>
        (text ?? string.Empty).Split(text?.Where(c => !char.IsLetterOrDigit(c)).Distinct().ToArray(), StringSplitOptions.RemoveEmptyEntries)
            .Select(SearchText.Fold)
            .Where(w => w.Length > 0);

    private HelpTopic InWordsOfTheShop(HelpTopic topic) => routes.HasFabric ? topic : topic with
    {
        Steps = [.. topic.Steps.Select(s => s with { Text = InWordsOfTheShop(s.Text, s.WithoutFabric, s.ForClothing), Image = PictureOf(s.Image) })],
        Notes = [.. topic.Notes.Select(n => n with { Text = InWordsOfTheShop(n.Text, n.WithoutFabric, n.ForClothing) })],
    };

    private string InWordsOfTheShop(string text, string? withoutFabric, string? forClothing) =>
        routes.HasFabric ? text : (routes.HasClothing ? forClothing : null) ?? withoutFabric ?? text;

    private string? PictureOf(string? image) =>
        (routes.HasClothing ? Existing(image + ClothingPicture) : null) ?? Existing(image + GeneralPicture) ?? image;

    private static string? Existing(string image) => HelpCatalog.Images.ContainsKey(image) ? image : null;

    private bool IsFor(HelpTopic topic, ClaimsPrincipal user) =>
        routes.Exists(topic.Href)
        && (topic.Needs is not { } needs || routes.Exists(needs))
        && (topic.Permission is not { } permission || Permissions.RolesFor(permission).Any(user.IsInRole));
}
