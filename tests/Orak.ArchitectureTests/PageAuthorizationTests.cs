using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Orak.SharedKernel.Authorization;
using Orak.Web.Cms;
using Orak.Web.Cms.Components.Account;

namespace Orak.ArchitectureTests;

/// <summary>SECURITY.md §3: every CMS page names the policy that guards it.</summary>
[Trait("Feature", "F-IDN-06")]
public sealed class PageAuthorizationTests
{
    private static readonly string[] PolicyNames =
        [Policies.RequireSuperAdmin, Policies.RequireTenantOwner, Policies.RequireTenantStaff];

    // Pages without a policy. Extending this list requires a reason here and in SECURITY.md §3.
    private static readonly Dictionary<Type, string> AllowList = new()
    {
        [typeof(Login)] = "anonymous: nobody is signed in yet",
        [typeof(ForgotPassword)] = "anonymous: for whoever cannot sign in",
        [typeof(Account)] = "any signed-in user, for their own account only",
        [typeof(ChangePassword)] = "any signed-in user, because every role can hold a temporary password",
    };

    private static IReadOnlyList<Type> Pages { get; } = [.. RoutablePages(typeof(CmsHost).Assembly.GetTypes())];

    [Fact]
    public void Pages_AreFound()
    {
        var routes = Pages.SelectMany(p => p.GetCustomAttributes<RouteAttribute>()).Select(r => r.Template).ToList();

        routes.ShouldContain("/");
        routes.ShouldContain("/platform");
    }

    [Fact]
    public void Pages_OutsideTheAllowList_NameAPolicy() =>
        WithoutPolicy(Pages.Except(AllowList.Keys)).ShouldBeEmpty();

    [Fact]
    public void AllowList_HasOnlyPagesThatNeedIt() =>
        WithoutPolicy(Pages).ShouldBe(AllowList.Keys.Select(t => t.FullName), ignoreOrder: true);

    [Fact]
    public void AllowListedPages_OnlyLoginAndForgotPasswordAreAnonymous()
    {
        Pages.Where(p => p.IsDefined(typeof(AllowAnonymousAttribute))).ShouldBe([typeof(Login), typeof(ForgotPassword)], ignoreOrder: true);
        typeof(ChangePassword).IsDefined(typeof(AuthorizeAttribute)).ShouldBeTrue();
        typeof(Account).IsDefined(typeof(AuthorizeAttribute)).ShouldBeTrue();
    }

    // Deliberate violations: the rule must be able to fail.
    [Fact]
    public void Rule_DeliberateViolations_AreReported()
    {
        Type[] fixtures =
        [
            typeof(Guarded),
            typeof(GuardedTwice),
            typeof(NotAPage),
            typeof(Open),
            typeof(SignedInOnly),
            typeof(RoleOnly),
            typeof(UnknownPolicy),
            typeof(GuardedButAnonymous),
        ];

        WithoutPolicy(RoutablePages(fixtures)).ShouldBe(
            new[]
            {
                typeof(Open),
                typeof(SignedInOnly),
                typeof(RoleOnly),
                typeof(UnknownPolicy),
                typeof(GuardedButAnonymous),
            }.Select(t => t.FullName));
    }

    private static IEnumerable<Type> RoutablePages(IEnumerable<Type> types) =>
        types.Where(t => typeof(IComponent).IsAssignableFrom(t) && t.IsDefined(typeof(RouteAttribute)));

    // AllowAnonymous wins over any policy on the same page.
    private static IEnumerable<string?> WithoutPolicy(IEnumerable<Type> pages) =>
        pages.Where(p => p.IsDefined(typeof(AllowAnonymousAttribute))
                || !p.GetCustomAttributes<AuthorizeAttribute>().Any(a => PolicyNames.Contains(a.Policy)))
            .Select(p => p.FullName);

    [Route("/guarded")]
    [Authorize(Policy = Policies.RequireTenantOwner)]
    private sealed class Guarded : ComponentBase;

    // As the pages under Pages/, whose _Imports.razor adds a plain Authorize.
    [Route("/guarded-twice")]
    [Authorize]
    [Authorize(Policy = Policies.RequireTenantStaff)]
    private sealed class GuardedTwice : ComponentBase;

    private sealed class NotAPage : ComponentBase;

    [Route("/open")]
    private sealed class Open : ComponentBase;

    [Route("/signed-in-only")]
    [Authorize]
    private sealed class SignedInOnly : ComponentBase;

    [Route("/role-only")]
    [Authorize(Roles = "TenantOwner")]
    private sealed class RoleOnly : ComponentBase;

    [Route("/unknown-policy")]
    [Authorize(Policy = "RequireSomebody")]
    private sealed class UnknownPolicy : ComponentBase;

    [Route("/guarded-but-anonymous")]
    [Authorize(Policy = Policies.RequireSuperAdmin)]
    [AllowAnonymous]
    private sealed class GuardedButAnonymous : ComponentBase;
}
