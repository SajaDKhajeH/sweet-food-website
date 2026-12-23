using Orak.SharedKernel.Configuration;

namespace Orak.Web.Common;

/// <summary>
/// Leads plain HTTP to HTTPS (<see cref="SecurityOptions.RequireHttps"/>): passwords, codes and addresses are typed here.
/// Probes and the requests of a certificate authority go on.
/// </summary>
internal sealed class HttpsOnly(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (request.IsHttps
            || request.Path.StartsWithSegments("/health")
            || request.Path.StartsWithSegments("/.well-known/acme-challenge"))
        {
            return next(context);
        }

        // 308 keeps the method and body of a form.
        context.Response.StatusCode = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)
            ? StatusCodes.Status301MovedPermanently
            : StatusCodes.Status308PermanentRedirect;
        context.Response.Headers.Location =
            $"https://{new HostString(request.Host.Host).ToUriComponent()}{request.PathBase.ToUriComponent()}{request.Path.ToUriComponent()}{request.QueryString.ToUriComponent()}";
        return Task.CompletedTask;
    }
}
