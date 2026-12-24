using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public.Pages.Studio;

[OutputCache(PolicyName = PageCachePolicy.Plain)]
public sealed class ContactModel(StudioSiteReader site, ITenantContext tenantContext) : StudioPageModel(tenantContext)
{
    public IReadOnlyList<QuestionAnswer> Questions { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct) => Questions = await site.ListQuestionsAsync(ct);
}
