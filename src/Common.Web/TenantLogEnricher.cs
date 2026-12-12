using Orak.SharedKernel.Tenancy;
using Serilog.Core;
using Serilog.Events;

namespace Orak.Web.Common;

internal sealed class TenantLogEnricher(IHttpContextAccessor accessor) : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (accessor.HttpContext?.Features.Get<Microsoft.AspNetCore.Http.Features.IServiceProvidersFeature>() is not null
            && accessor.HttpContext.RequestServices.GetService<ITenantContext>()?.TenantId is { } tenantId)
        {
            logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("TenantId", tenantId));
        }
    }
}
