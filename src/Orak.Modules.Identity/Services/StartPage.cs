using System.Security.Claims;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Identity.Services;

/// <summary>The CMS page a signed-in user starts at.</summary>
public static class StartPage
{
    public static string For(ClaimsPrincipal principal) => principal.IsInRole(Roles.SuperAdmin) ? "/platform" : "/";
}
