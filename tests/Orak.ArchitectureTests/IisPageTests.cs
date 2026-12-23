using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Orak.ArchitectureTests;

/// <summary>The pages that IIS shows while the apps cannot answer (DEPLOYMENT.md §12).</summary>
public sealed partial class IisPageTests
{
    private const string Updating = "deploy/iis/app_offline.htm";

    private static string Read(string path) => File.ReadAllText(Path.Combine(RepositoryFiles.Root, path));

    [Theory]
    [Trait("Feature", "F-FND-08")]
    [InlineData(Updating)]
    [InlineData("src/Common.Web/Iis/error.htm")]
    [InlineData("src/Common.Web/Iis/not-found.htm")]
    public void Page_IsPersian_AndNeedsNoOtherFile(string path)
    {
        var html = Read(path);

        html.ShouldContain("<html lang=\"fa\" dir=\"rtl\">");
        html.ShouldNotContain("<script");
        html.ShouldNotContain("@import");
        References().Matches(html).Select(m => m.Groups["to"].Value)
            .ShouldAllBe(to => to == string.Empty || to == "/" || to.StartsWith("data:font/woff2;base64,", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Feature", "F-FND-08")]
    public void UpdatingPage_OpensTheSiteAgainByItself() =>
        Read(Updating).ShouldContain("<meta http-equiv=\"refresh\"");

    [Fact]
    [Trait("Feature", "F-FND-08")]
    public void WebConfig_OfBothApps_IsTheSame_AndNamesPagesThatArePublished()
    {
        var config = Read("src/Orak.Web.Public/web.config");
        Read("src/Orak.Web.Cms/web.config").ShouldBe(config);

        var errors = XDocument.Parse(config).Descendants("httpErrors").ShouldHaveSingleItem();

        // IIS does not let a site set this one: the whole site would answer 500.19.
        errors.Attribute("defaultPath").ShouldBeNull();
        var pages = errors.Elements("error").Select(e => e.Attribute("path")!.Value).ToList();
        pages.ShouldNotBeEmpty();
        foreach (var page in pages)
        {
            page.ShouldStartWith("iis\\");
            File.Exists(Path.Combine(RepositoryFiles.Root, "src/Common.Web/Iis", page["iis\\".Length..])).ShouldBeTrue(page);
        }
    }

    // A file linked into both apps is published, but `dotnet run` does not find it.
    [Fact]
    [Trait("Feature", "F-FND-08")]
    public void ErrorPageStylesheet_OfBothApps_IsTheSame() =>
        Read("src/Orak.Web.Cms/wwwroot/css/error-page.css").ShouldBe(Read("src/Orak.Web.Public/wwwroot/css/error-page.css"));

    [Theory]
    [Trait("Feature", "F-CNT-19")]
    [InlineData("css/waiting.css")]
    [InlineData("js/waiting.js")]
    public void SignsOfWaiting_OfBothApps_AreTheSame(string file) =>
        Read($"src/Orak.Web.Cms/wwwroot/{file}").ShouldBe(Read($"src/Orak.Web.Public/wwwroot/{file}"));

    [GeneratedRegex("""(?:(?:src|href|srcset|action)="|url\(["']?)(?<to>[^"')]*)""")]
    private static partial Regex References();
}
