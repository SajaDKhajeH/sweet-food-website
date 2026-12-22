using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public;

/// <summary>
/// One address per page (SEO-PWA.md §1.4): another host of the tenant, a slash at the end and Latin capitals lead to the
/// address without them, permanently and in one step.
/// </summary>
internal sealed class CanonicalAddressMiddleware(RequestDelegate next)
{
    // Asked for by a certificate authority on the very host it names.
    private const string AcmePath = "/.well-known/acme-challenge";

    public Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        var request = context.Request;

        // Without a tenant it is a file of the app or a health probe, the same on every host.
        if (tenantContext.Tenant is not { } tenant || request.Path.StartsWithSegments(AcmePath))
        {
            return next(context);
        }

        var host = tenant.PrimaryHost is { } primary && !primary.Equals(request.Host.Host, StringComparison.OrdinalIgnoreCase)
            ? request.Host.Port is { } port ? new HostString(primary, port) : new HostString(primary)
            : request.Host;
        var path = Path(context);
        if (host == request.Host && path == request.Path)
        {
            return next(context);
        }

        // An address in ASCII, whatever the visitor typed; 308 keeps the method and body of a form.
        var isRead = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);
        context.Response.StatusCode = isRead ? StatusCodes.Status301MovedPermanently : StatusCodes.Status308PermanentRedirect;
        context.Response.Headers.Location =
            $"{request.Scheme}://{host.ToUriComponent()}{request.PathBase.ToUriComponent()}{path.ToUriComponent()}{request.QueryString.ToUriComponent()}";
        return Task.CompletedTask;
    }

    private static PathString Path(HttpContext context)
    {
        var path = context.Request.Path;
        if (context.GetEndpoint()?.Metadata.GetMetadata<PageActionDescriptor>() is null || path.Value is not { Length: > 1 } value)
        {
            return path;
        }

        // Only Latin letters are lowered: every slug is stored in lower case.
        var clean = string.Create(value.Length, value, static (span, source) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = char.IsAsciiLetterUpper(source[i]) ? char.ToLowerInvariant(source[i]) : source[i];
            }
        }).TrimEnd('/');
        return clean.Length == 0 ? "/" : new PathString(clean);
    }
}
