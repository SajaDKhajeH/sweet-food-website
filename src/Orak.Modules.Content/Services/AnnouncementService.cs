using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Content.Services;

/// <summary>The line above every page of the site. For all staff, like the pages (SECURITY.md §3).</summary>
public sealed class AnnouncementService(
    OrakDbContext db,
    ITenantContext tenantContext,
    IPermissionGuard guard,
    IAuditService audit,
    ICacheInvalidationPublisher cache,
    TimeProvider clock)
{
    public async Task<Result<AnnouncementInput>> GetAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditPages) is { IsSuccess: false } denied)
        {
            return Result.Failure<AnnouncementInput>(denied.Error!);
        }

        return Result.Success(ToInput(await db.Set<SiteSettings>().AsNoTracking().SingleOrDefaultAsync(ct)));
    }

    /// <returns>The announcement as stored, to go on editing with.</returns>
    public async Task<Result<AnnouncementInput>> SaveAsync(AnnouncementInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditPages) is { IsSuccess: false } denied)
        {
            return Result.Failure<AnnouncementInput>(denied.Error!);
        }

        List<Error> problems = [];
        var text = Read(input.Text, AnnouncementInput.TextMaxLength, nameof(input.Text));
        var link = Read(input.Link, AnnouncementInput.LinkMaxLength, nameof(input.Link));
        if (link is not null && !IsLink(link))
        {
            Fail(ContentErrors.AnnouncementLinkInvalid, nameof(input.Link));
        }
        else if (link is not null && text is null)
        {
            Fail(ContentErrors.AnnouncementLinkAlone, nameof(input.Text));
        }

        DateTimeOffset? endsAt = null;
        if (!string.IsNullOrWhiteSpace(input.LastDay))
        {
            if (JalaliDate.TryParse(input.LastDay, out var day) && day >= TehranTime.DayOf(clock.GetUtcNow()))
            {
                endsAt = TehranTime.StartOf(day.AddDays(1));
            }
            else if (text is not null)
            {
                Fail(ContentErrors.AnnouncementEndInvalid, nameof(input.LastDay));
            }
        }

        if (problems is [var first, .. var others])
        {
            return Result.Failure<AnnouncementInput>(first with { Others = others });
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var settings = await db.Set<SiteSettings>().SingleOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = SiteSettings.Named(tenantContext.Tenant!.Name);
            db.Add(settings);
        }
        else if (input.Version is null || !settings.RowVersion.AsSpan().SequenceEqual(input.Version))
        {
            return Result.Failure<AnnouncementInput>(ContentErrors.SiteSettingsConflict);
        }

        var before = settings.AnnouncementText;
        settings.Announce(text, link, endsAt);
        if (db.Entry(settings).State == EntityState.Unchanged)
        {
            return Result.Success(ToInput(settings));
        }

        audit.Record(text is null
            ? new AuditEntry("Announcement.Removed", nameof(SiteSettings), settings.Id, Named(before))
            : new AuditEntry("Announcement.Saved", nameof(SiteSettings), settings.Id, Named(text)));
        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<AnnouncementInput>(ContentErrors.SiteSettingsConflict);
        }

        return Result.Success(ToInput(settings));

        static Dictionary<string, string> Named(string? name) => new() { ["name"] = name ?? string.Empty };

        string? Read(string? value, int maxLength, string field)
        {
            var read = PersianText.Normalize(value);
            if (read.Length > maxLength)
            {
                Fail(ContentErrors.TextTooLong, field);
            }

            return read.Length == 0 ? null : read;
        }

        void Fail(Error problem, string field) => problems.Add(problem with
        {
            Details = new Dictionary<string, string> { [SiteSettingsService.ErrorField] = field },
        });
    }

    /// <summary>A path of this site, or a page elsewhere; nothing that runs a script or goes to another scheme.</summary>
    private static bool IsLink(string link) =>
        !link.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\')
        && (link.StartsWith('/')
            ? !link.StartsWith("//", StringComparison.Ordinal)
            : Uri.TryCreate(link, UriKind.Absolute, out var address)
                && address.Scheme == Uri.UriSchemeHttps
                && address.UserInfo.Length == 0
                && link.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

    private static AnnouncementInput ToInput(SiteSettings? settings) => new()
    {
        Text = settings?.AnnouncementText,
        Link = settings?.AnnouncementLink,
        LastDay = settings?.AnnouncementEndsAt is { } end ? JalaliDate.Format(TehranTime.DayOf(end).AddDays(-1)) : null,
        Version = settings?.RowVersion,
    };
}
