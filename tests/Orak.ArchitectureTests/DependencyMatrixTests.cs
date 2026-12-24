using System.Xml.Linq;
using NetArchTest.Rules;
using Orak.Modules.Content;

namespace Orak.ArchitectureTests;

[Trait("Feature", "F-FND-05")]
public sealed class DependencyMatrixTests
{
    private const string Kernel = "Orak.SharedKernel";
    private const string Persistence = "Orak.Persistence";
    private const string Modules = "Orak.Modules.";

    private static readonly string[] Base = [Kernel, Persistence];

    private static readonly string[] Vertical = [.. Base, Modules + "Content", Modules + "Media", Modules + "Forms"];

    private static readonly string[] AllLibraries =
    [
        .. Base,
        .. new[] { "Platform", "Identity", "Content", "Media", "Forms", "Bakery", "CookingTeacher", "Shop", "Studio" }
            .Select(m => Modules + m),
    ];

    // ARCHITECTURE.md §3.1.
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        [Kernel] = [],
        [Persistence] = [Kernel],
        [Modules + "Platform"] = Base,
        [Modules + "Identity"] = Base,
        [Modules + "Media"] = Base,
        [Modules + "Content"] = [.. Base, Modules + "Media"],
        [Modules + "Forms"] = Base,
        [Modules + "Bakery"] = Vertical,
        [Modules + "CookingTeacher"] = Vertical,
        [Modules + "Shop"] = Vertical,
        [Modules + "Studio"] = Vertical,
        ["Orak.Web.Public"] = AllLibraries,
        ["Orak.Web.Cms"] = AllLibraries,
    };

    private static IEnumerable<string> Forbidden(IEnumerable<(string Project, string Reference)> references) =>
        references
            .Where(r => !Allowed.TryGetValue(r.Project, out var allowed) || !allowed.Contains(r.Reference))
            .Select(r => $"{r.Project} -> {r.Reference}");

    [Fact]
    public void ProjectReferences_FollowTheMatrix()
    {
        var projects = Directory.GetFiles(Path.Combine(RepositoryFiles.Root, "src"), "*.csproj", SearchOption.AllDirectories);
        var references = projects.SelectMany(project => XDocument.Load(project)
            .Descendants("ProjectReference")
            .Select(r => (
                Path.GetFileNameWithoutExtension(project),
                Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')))));

        projects.Select(Path.GetFileNameWithoutExtension).Order().ShouldBe(Allowed.Keys.Order());
        Forbidden(references).ShouldBeEmpty();
    }

    [Fact]
    public void Matrix_DeliberateViolation_IsReported() =>
        Forbidden([(Modules + "Platform", Modules + "Content"), (Kernel, Persistence)]).Count().ShouldBe(2);

    [Fact]
    public void Content_UsesMediaContractsOnly()
    {
        var result = Types.InAssembly(ContentModuleRegistration.Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Orak.Modules.Media.Domain", "Orak.Modules.Media.Persistence")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue();
    }
}
