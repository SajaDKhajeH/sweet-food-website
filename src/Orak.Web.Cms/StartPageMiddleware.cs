using Orak.Modules.Identity.Services;

namespace Orak.Web.Cms;

/// <summary>
/// Sends a user whose panel starts elsewhere there from the root: anyone may have typed the bare address, and the
/// home page is for tenant staff only.
/// </summary>
internal sealed class StartPageMiddleware(RequestDelegate next)
{
    private const string Root = "/";

    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path == Root
            && HttpMethods.IsGet(context.Request.Method)
            && context.User.Identity?.IsAuthenticated == true
            && StartPage.For(context.User) is var start and not Root)
        {
            context.Response.Redirect(context.Request.PathBase + start);
            return Task.CompletedTask;
        }

        return next(context);
    }
}
