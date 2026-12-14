using Orak.Modules.Identity.Services;

namespace Orak.Web.Cms;

/// <summary>
/// Keeps a user with a temporary password on the change page (F-IDN-04). Everything is refused unless its endpoint
/// is marked with <see cref="AllowBeforePasswordChangeAttribute"/>; health checks are open to anyone.
/// </summary>
internal sealed class PasswordChangeGate(RequestDelegate next)
{
    public const string ChangePasswordPath = "/account/change-password";

    public Task InvokeAsync(HttpContext context)
    {
        if (!context.User.HasClaim(c => c.Type == PasswordChangeService.MustChangePasswordClaim)
            || context.GetEndpoint()?.Metadata.GetMetadata<AllowBeforePasswordChangeAttribute>() is not null
            || context.Request.Path.StartsWithSegments("/health"))
        {
            return next(context);
        }

        // Only a page navigation is sent on. Blazor's own requests are refused, so that no circuit starts.
        var method = context.Request.Method;
        if ((HttpMethods.IsGet(method) || HttpMethods.IsHead(method))
            && !context.Request.Path.StartsWithSegments("/_blazor"))
        {
            context.Response.Redirect(context.Request.PathBase + ChangePasswordPath);
        }
        else
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        }

        return Task.CompletedTask;
    }
}
