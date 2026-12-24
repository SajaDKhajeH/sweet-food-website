using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public;

/// <summary>
/// A page whose address other kinds of sites may use one day for a page of their own, so <c>VerticalCatalog</c> does not
/// refuse it to them. Until then they have nothing there.
/// </summary>
public abstract class StudioPageModel(ITenantContext tenantContext) : PageModel
{
    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
    {
        if (tenantContext.Tenant?.Vertical != Vertical.Studio)
        {
            context.Result = NotFound();
        }
    }
}
