namespace Orak.Web.Cms;

/// <summary>
/// Opens a circuit only for somebody who is signed in. The pages without a session need none, and each circuit takes
/// memory of the server for as long as it stays open.
/// </summary>
internal sealed class CircuitGate(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true || !context.Request.Path.StartsWithSegments("/_blazor"))
        {
            return next(context);
        }

        // Not a redirect: the script would follow it to the login page and ask there again and again.
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }
}
