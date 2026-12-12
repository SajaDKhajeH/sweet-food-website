using System.Net;
using System.Text.RegularExpressions;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>The CMS login page as a browser uses it.</summary>
internal static partial class LoginForm
{
    public const string LoginPath = "/account/login";
    public const string LogoutPath = "/account/logout";
    public const string CookieName = "__Host-orak.auth";

    // What a browser posts: the names the page renders.
    public const string MobileField = "Input.Mobile";
    public const string PasswordField = "Input.Password";
    public const string RememberMeField = "Input.RememberMe";
    public const string Mobile = "09121234567";
    public const string Password = "vlqzkhtwpm";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<HttpResponseMessage> SignIn(
        HttpClient client,
        string mobile = Mobile,
        string password = Password,
        bool rememberMe = false,
        string? returnUrl = null)
    {
        var post = await PrepareSignIn(client, mobile, password, rememberMe, returnUrl);
        return await post();
    }

    // Posts what the rendered form would, so that a name the page does not render cannot pass. The page is
    // fetched here and posted by the caller, so that several posts can be sent at the same moment.
    public static async Task<Func<Task<HttpResponseMessage>>> PrepareSignIn(
        HttpClient client,
        string mobile = Mobile,
        string password = Password,
        bool rememberMe = false,
        string? returnUrl = null)
    {
        var url = returnUrl is null ? LoginPath : $"{LoginPath}?ReturnUrl={Uri.EscapeDataString(returnUrl)}";
        var page = await client.GetStringAsync(url, Ct);

        var form = PostForm().Match(page);
        form.Success.ShouldBeTrue("the page renders no post form");
        var fields = new Dictionary<string, string>();
        foreach (Match input in InputElement().Matches(form.Value))
        {
            var attributes = Attribute().Matches(input.Value).ToDictionary(
                a => a.Groups["name"].Value,
                a => WebUtility.HtmlDecode(a.Groups["value"].Value));
            if (attributes.GetValueOrDefault("type") != "checkbox" || rememberMe)
            {
                fields.Add(attributes["name"], attributes.GetValueOrDefault("value", string.Empty));
            }
        }

        fields.ShouldContainKey(MobileField);
        fields.ShouldContainKey(PasswordField);
        fields.ContainsKey(RememberMeField).ShouldBe(rememberMe);
        fields[MobileField] = mobile;
        fields[PasswordField] = password;

        var action = Attribute().Matches(form.Groups["tag"].Value)
            .SingleOrDefault(a => a.Groups["name"].Value == "action")?.Groups["value"].Value;
        return () => client.PostAsync(
            action is null ? url : WebUtility.HtmlDecode(action),
            new FormUrlEncodedContent(fields),
            Ct);
    }

    public static FormUrlEncodedContent Form(string mobile, string password) =>
        new(new Dictionary<string, string>
        {
            ["_handler"] = "login",
            [MobileField] = mobile,
            [PasswordField] = password,
        });

    // The antiforgery token, the persisted component state and the echoed mobile.
    public static string WithoutPerRequestValues(string page)
    {
        page = TokenField().Replace(page, "name=\"__RequestVerificationToken\"");
        page = ComponentState().Replace(page, string.Empty);
        return MobileInput().Replace(page, input => ValueAttribute().Replace(input.Value, string.Empty));
    }

    public static FormUrlEncodedContent TokenOnly(string page) =>
        new(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(page) });

    public static string Token(string page)
    {
        var field = TokenField().Match(page);
        field.Success.ShouldBeTrue("the page carries no antiforgery token");
        return WebUtility.HtmlDecode(field.Groups["value"].Value);
    }

    public static string? AuthCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.SingleOrDefault(c => c.StartsWith($"{CookieName}=", StringComparison.Ordinal))
            : null;

    // The redirect as a path on this site, or in full when it leads elsewhere.
    public static string Target(HttpResponseMessage response)
    {
        var uri = new Uri(new Uri("https://localhost"), response.Headers.Location.ShouldNotBeNull());
        return uri.Host == "localhost" ? uri.PathAndQuery : uri.ToString();
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"(?<value>[^\"]+)\"")]
    private static partial Regex TokenField();

    [GeneratedRegex("(?<tag><form\\b[^>]*method=\"post\"[^>]*>).*?</form>", RegexOptions.Singleline)]
    private static partial Regex PostForm();

    [GeneratedRegex("<input\\b[^>]*>")]
    private static partial Regex InputElement();

    [GeneratedRegex("(?<name>[\\w-]+)=\"(?<value>[^\"]*)\"")]
    private static partial Regex Attribute();

    [GeneratedRegex("<!--Blazor-Server-Component-State:[^>]*-->")]
    private static partial Regex ComponentState();

    [GeneratedRegex("<input id=\"mobile\"[^>]*>")]
    private static partial Regex MobileInput();

    [GeneratedRegex(" value=\"[^\"]*\"")]
    private static partial Regex ValueAttribute();
}
