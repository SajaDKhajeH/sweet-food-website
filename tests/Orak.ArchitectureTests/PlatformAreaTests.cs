using System.Text.RegularExpressions;
using Orak.Web.Cms.Components.Pages.Platform;

namespace Orak.ArchitectureTests;

/// <summary>The Super Admin area of the CMS.</summary>
public sealed partial class PlatformAreaTests
{
    // The recorded actions are the only source of the list, so a new one cannot be forgotten in the viewer.
    [Fact]
    [Trait("Feature", "F-PLT-07")]
    public void AuditActions_RecordedInTheSources_AreExactlyTheNamedOnes()
    {
        var recorded = RepositoryFiles.Sources
            .SelectMany(f => RecordedAction().Matches(f.Content).Concat(StatusAction().Matches(f.Content)))
            .Select(m => m.Groups["action"].Value)
            .Distinct();

        recorded.ShouldBe(AuditActionNames.All, ignoreOrder: true);
    }

    // They authorize nobody: the CMS goes through TenantManagement, which does.
    [Fact]
    [Trait("Feature", "F-PLT-04")]
    public void Components_DoNotUseTheServicesWithoutAuthorization()
    {
        string[] unguarded =
            ["ITenantProvisioningService", "ITenantAdministration", "OperatorPasswordReset", "SuperAdminCreator", "ITenantOwnerCreator"];

        RepositoryFiles.Sources
            .Where(f => f.Path.StartsWith("src/Orak.Web.Cms/Components/", StringComparison.Ordinal)
                && unguarded.Any(name => f.Content.Contains(name, StringComparison.Ordinal)))
            .Select(f => f.Path)
            .ShouldBeEmpty();
    }

    [GeneratedRegex(""""\bnew AuditEntry\(\s*"(?<action>[\w.]+)"""")]
    private static partial Regex RecordedAction();

    // TenantManagement passes the name on to the one place that records it.
    [GeneratedRegex(""""\bChange(WithReason)?Async\(id, "(?<action>[\w.]+)"""")]
    private static partial Regex StatusAction();
}
