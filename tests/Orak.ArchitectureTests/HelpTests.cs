using System.Reflection;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Security;
using Orak.Web.Cms;
using Orak.Web.Cms.Help;

namespace Orak.ArchitectureTests;

/// <summary>CMS-UX.md, "Help": a page, a button or a picture that changes must not leave the help behind.</summary>
[Trait("Feature", "F-CNT-20")]
[Trait("Feature", "F-CNT-22")]
public sealed class HelpTests
{
    private const int MaxSteps = 5;
    private const int MaxStepLength = 230;

    private static readonly string Cms = Path.Combine(RepositoryFiles.Root, "src", "Orak.Web.Cms");

    private static readonly HashSet<string> Defined = XDocument
        .Load(Path.Combine(RepositoryFiles.Root, "src", "Common.Web", "SharedResource.resx"))
        .Root!.Elements("data")
        .Select(e => e.Attribute("name")!.Value)
        .ToHashSet(StringComparer.Ordinal);

    // The pages of a tenant, with the policy of each.
    private static IReadOnlyList<(string Route, string Policy)> Pages { get; } =
    [
        .. from page in typeof(CmsHost).Assembly.GetTypes()
           from policy in page.GetCustomAttributes<AuthorizeAttribute>().Select(a => a.Policy)
           where policy is Policies.RequireTenantStaff or Policies.RequireTenantOwner
           from route in page.GetCustomAttributes<RouteAttribute>()
           select (route.Template, policy),
    ];

    private static IEnumerable<HelpTopic> Topics => HelpCatalog.Topics.Values;

    [Fact]
    public void EveryPageOfATenant_HasHelp()
    {
        Pages.Count.ShouldBeGreaterThan(30);

        Pages.Select(p => p.Route).Where(route => HelpCatalog.PageAt(Sample(route)) is not { Topics.Count: > 0 }).ShouldBeEmpty();
    }

    [Fact]
    public void Pages_AreReachedByTheirOwnAddress() =>
        HelpCatalog.Pages.Where(p => HelpCatalog.PageAt(p.Path) != p).ShouldBeEmpty();

    [Fact]
    public void Buttons_AreNamedByResourcesThatExist() =>
        Topics.SelectMany(t => t.Steps.SelectMany(s => new[] { s.Text, s.WithoutFabric, s.ForClothing })
                .Concat(t.Notes.SelectMany(n => new[] { n.When, n.Text, n.WithoutFabric, n.ForClothing }))
                .OfType<string>().SelectMany(HelpText.KeysIn).Append(t.Page))
            .Concat(HelpCatalog.Pages.Select(p => p.Name))
            .Except(Defined)
            .ShouldBeEmpty();

    [Fact]
    public void Topics_AreAllInTheList_AndThoseOfPagesExist()
    {
        var files = Directory.GetFiles(Path.Combine(Cms, "Help", "Topics")).Select(f => Path.GetFileNameWithoutExtension(f));

        HelpCatalog.Topics.Keys.ShouldBe(files, ignoreOrder: true);
        HelpCatalog.Pages.SelectMany(p => p.Topics).Except(HelpCatalog.Topics.Keys).ShouldBeEmpty();
    }

    [Fact]
    public void Topics_LeadToAPageThatTheirReaderMayOpen()
    {
        foreach (var topic in Topics.Where(t => t.Href != "/account"))
        {
            var page = Pages.Where(p => p.Route == topic.Href).ShouldHaveSingleItem(topic.Slug);
            var isForEditors = topic.Permission is not { } permission || Permissions.RolesFor(permission).Contains(Roles.TenantEditor);
            (isForEditors && page.Policy == Policies.RequireTenantOwner).ShouldBeFalse(topic.Slug);
        }
    }

    [Fact]
    public void Topics_AreShort()
    {
        Topics.Where(t => t.Steps.Count is 0 or > MaxSteps).Select(t => t.Slug).ShouldBeEmpty();
        Topics.SelectMany(t => t.Steps).SelectMany(s => new[] { s.Text, s.WithoutFabric, s.ForClothing })
            .Where(text => text?.Length > MaxStepLength).ShouldBeEmpty();
    }

    [Fact]
    public void Pictures_ExistAndAreAllUsed()
    {
        var used = Topics.SelectMany(t => t.Steps).Select(s => s.Image).OfType<string>().ToHashSet(StringComparer.Ordinal);
        used.UnionWith([.. new[] { HelpLibrary.GeneralPicture, HelpLibrary.ClothingPicture }
            .SelectMany(ending => used.Select(name => name + ending)).Where(HelpCatalog.Images.ContainsKey)]);
        var files = Directory.GetFiles(Path.Combine(Cms, "wwwroot", "help")).Select(f => Path.GetFileName(f));

        files.ShouldBe(used.Select(name => $"{name}.webp"), ignoreOrder: true);
        HelpCatalog.Images.Keys.ShouldBe(used, ignoreOrder: true);
    }

    private static string Sample(string route) =>
        string.Join('/', route.Split('/').Select(part => part.StartsWith('{') ? "x" : part));
}
