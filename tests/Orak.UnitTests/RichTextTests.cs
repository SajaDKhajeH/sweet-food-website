using Orak.Modules.Content.Services;

namespace Orak.UnitTests;

[Trait("Feature", "F-CNT-06")]
public sealed class RichTextTests
{
    private const string Media = "/media/0193b7c00000700080000000000000ff/md";

    [Theory]
    [InlineData("<h2>a</h2><h3>b</h3><h4>c</h4>")]
    [InlineData("<p>a <strong>b</strong> <em>c</em> <u>d</u><br>e</p>")]
    [InlineData("<ul><li><p>a</p></li></ul><ol><li>b</li></ol><blockquote><p>c</p></blockquote>")]
    [InlineData("<table><thead><tr><th colspan=\"2\">a</th></tr></thead><tbody><tr><td>b</td><td>c</td></tr></tbody></table>")]
    [InlineData("<p><a href=\"/shop\">a</a> <a href=\"tel:02112345678\">b</a> <a href=\"mailto:a@example.ir\">c</a></p>")]
    [InlineData("<p><img src=\"" + Media + "\" alt=\"d\" width=\"800\" height=\"400\"></p>")]
    [InlineData("<p>&lt;script&gt; 5 &gt; 3 &amp; 2</p>")]
    public void Sanitize_AllowedMarkup_IsKeptAsItIs(string html) => RichText.Sanitize(html).ShouldBe(html);

    [Theory]
    [InlineData("https://example.ir/a?b=1")]
    [InlineData("HTTP://example.ir")]
    [InlineData("//example.ir")]
    public void Sanitize_LinkToAnotherSite_IsMarkedAsSuch(string address) =>
        RichText.Sanitize($"<a href=\"{address}\" rel=\"dofollow\" target=\"x\">a</a>")
            .ShouldBe($"<a href=\"{address}\" rel=\"nofollow noopener noreferrer\" target=\"_blank\">a</a>");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<p></p>")]
    [InlineData("<p> <br></p>")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<!-- a -->")]
    public void Sanitize_NothingToSee_IsNull(string? html) => RichText.Sanitize(html).ShouldBeNull();

    [Theory]
    [InlineData("https://evil.example/a.png")]
    [InlineData("//evil.example/media/0193b7c00000700080000000000000ff/md")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("/media/0193b7c00000700080000000000000ff/md?x=1")]
    [InlineData("/media/../account/logout")]
    public void Sanitize_ImageThatIsNotOfTheMediaLibrary_IsRemoved(string address) =>
        RichText.Sanitize($"<p>a<img src=\"{address}\"></p>").ShouldBe("<p>a</p>");

    public static TheoryData<string> Attacks =>
    [
        "<script>alert(1)</script>",
        "<SCRIPT SRC=//evil.example/x.js></SCRIPT>",
        "<scr<script>ipt>alert(1)</scr</script>ipt>",
        "<img src=x onerror=alert(1)>",
        "<img src=\"" + Media + "\" onerror=\"alert(1)\" onload=alert(1)>",
        "<img/src=`x`onerror=alert(1)>",
        "<p onclick=\"alert(1)\" onmouseover=alert(1)>a</p>",
        "<a href=\"javascript:alert(1)\">a</a>",
        "<a href=\"JaVaScRiPt:alert(1)\">a</a>",
        "<a href=\" &#14; javascript:alert(1)\">a</a>",
        "<a href=\"jav&#x09;ascript:alert(1)\">a</a>",
        "<a href=\"jav\nascript:alert(1)\">a</a>",
        "<a href=\"&#106;&#97;&#118;&#97;script&colon;alert(1)\">a</a>",
        "<a href=\"vbscript:msgbox(1)\">a</a>",
        "<a href=\"data:text/html,<script>alert(1)</script>\">a</a>",
        "<a href=\"https://example.ir\" onclick=\"alert(1)\" style=\"position:fixed;inset:0\">a</a>",
        "<iframe src=\"https://evil.example\"></iframe>",
        "<iframe srcdoc=\"<script>alert(1)</script>\"></iframe>",
        "<object data=\"x.swf\"></object><embed src=\"x.swf\">",
        "<svg onload=alert(1)><script>alert(1)</script></svg>",
        "<svg><a xlink:href=\"javascript:alert(1)\"><text>a</text></a></svg>",
        "<math><mtext><table><mglyph><style><!--</style><img title=\"--&gt;&lt;img src=1 onerror=alert(1)&gt;\">",
        "<math><maction actiontype=\"statusline\" xlink:href=\"javascript:alert(1)\">a</maction></math>",
        "<noscript><p title=\"</noscript><img src=x onerror=alert(1)>\"></noscript>",
        "<template><script>alert(1)</script></template>",
        "<form action=\"https://evil.example\"><input name=\"password\"><button>a</button></form>",
        "<p style=\"background:url(javascript:alert(1))\">a</p>",
        "<p style=\"width:expression(alert(1))\" class=\"site-header\" id=\"content\">a</p>",
        "<style>body{display:none}</style><link rel=\"stylesheet\" href=\"//evil.example/x.css\">",
        "<meta http-equiv=\"refresh\" content=\"0;url=https://evil.example\"><base href=\"https://evil.example\">",
        "<table background=\"javascript:alert(1)\"><tr><td background=\"javascript:alert(1)\">a</td></tr></table>",
        "<!--[if IE]><script>alert(1)</script><![endif]-->",
        "<p>a</p><!-- --!><img src=x onerror=alert(1)> -->",
        "<textarea><img title=\"</textarea><img src=x onerror=alert(1)>\"></textarea>",
        "<video><source onerror=\"alert(1)\"></video><audio src=x onerror=alert(1)>",
        "<details open ontoggle=alert(1)>a</details>",
    ];

    // What is left is parsed again as a browser would and may hold nothing beyond the allow-list.
    [Theory]
    [MemberData(nameof(Attacks))]
    public void Sanitize_Attack_IsNeutralized(string html)
    {
        var result = RichText.Sanitize("<p>before</p>" + html).ShouldNotBeNull();

        result.ShouldStartWith("<p>before</p>");
        var document = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(result);
        foreach (var element in document.Body.ShouldNotBeNull().QuerySelectorAll("*"))
        {
            AllowedTags.ShouldContain(element.LocalName);
            foreach (var attribute in element.Attributes)
            {
                AllowedAttributes.ShouldContain(attribute.Name);
                if (attribute.Name is "href" or "src")
                {
                    attribute.Value.ShouldMatch(@"\A(?i:https?://|/|tel:|mailto:)");
                }
            }
        }

        RichText.Sanitize(result).ShouldBe(result, "a second pass must find nothing to change");
    }

    [Fact]
    public void Sanitize_VeryDeepMarkup_DoesNotBringTheProcessDown()
    {
        var html = string.Concat(Enumerable.Repeat("<blockquote>", RichText.MaxLength / 12)) + "a";

        Should.NotThrow(() => RichText.Sanitize(html));
    }

    [Fact]
    public void Sanitize_LongerThanAnyServiceAccepts_Throws() =>
        Should.Throw<ArgumentOutOfRangeException>(() => RichText.Sanitize(new string('a', RichText.MaxLength + 1)));

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public void ImageIds_FindsTheImagesOfTheSanitizedTextOnce()
    {
        var (first, second) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var html = RichText.Sanitize(
            $"<p>a</p><img alt='x' src='/media/{first:N}/md'><blockquote><img width=1 src=/media/{second:N}/lg></blockquote>"
            + $"<img src=\"/media/{first:N}/thumb\"><p>src=\"/media/ {Guid.CreateVersion7():N}</p><img src=\"https://a.example/media/{Guid.CreateVersion7():N}/md\">");

        RichText.ImageIds(html).ShouldBe([first, second]);
        RichText.ImageIds(null).ShouldBeEmpty();
    }

    private static readonly string[] AllowedTags =
    [
        "p", "br", "strong", "em", "u", "ul", "ol", "li", "h2", "h3", "h4", "a", "blockquote", "img",
        "table", "thead", "tbody", "tr", "th", "td",
    ];

    private static readonly string[] AllowedAttributes =
        ["href", "rel", "target", "src", "alt", "width", "height", "colspan", "rowspan"];
}
