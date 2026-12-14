using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>
/// What the application made of the last request: its tenant context and its user. It wraps the whole pipeline and
/// looks once the request has been handled.
/// </summary>
internal sealed class SessionProbe : IStartupFilter
{
    public Guid? TenantId { get; private set; }

    /// <summary>The principal a Blazor circuit opened by this request would get.</summary>
    public ClaimsPrincipal User { get; private set; } = new();

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            await nextMiddleware(context);
            TenantId = context.RequestServices.GetRequiredService<ITenantContext>().TenantId;
            User = context.User;
        });
        next(app);
    };
}
