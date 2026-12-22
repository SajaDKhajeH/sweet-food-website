using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Orak.ArchitectureTests;

[Trait("Feature", "F-FND-07")]
public sealed partial class ResourceTests
{
    private static readonly HashSet<string> Defined = XDocument
        .Load(Path.Combine(RepositoryFiles.Root, "src", "Common.Web", "SharedResource.resx"))
        .Root!.Elements("data")
        .Select(e => e.Attribute("name")!.Value)
        .ToHashSet(StringComparer.Ordinal);

    private static readonly HashSet<string> Used = RepositoryFiles.Sources
        .SelectMany(f => LocalizerKey().Matches(f.Content).Concat(ErrorMessageKey().Matches(f.Content)))
        .Select(m => m.Groups["key"].Value)
        .ToHashSet(StringComparer.Ordinal);

    [Fact]
    public void UsedKeys_AreAllDefined() => Used.Except(Defined).ShouldBeEmpty();

    [Fact]
    public void DefinedKeys_AreAllUsed() => Defined.Except(Used).ShouldBeEmpty();

    [GeneratedRegex("""\b(L|localizer)\["(?<key>[^"]+)"[],]""")]
    private static partial Regex LocalizerKey();

    // Error(Code, MessageKey): the key is localized wherever the error is shown.
    [GeneratedRegex(
        """
        \bnew Error\(\s*"[^"]*",\s*"(?<key>[^"]+)"
        """)]
    private static partial Regex ErrorMessageKey();
}
