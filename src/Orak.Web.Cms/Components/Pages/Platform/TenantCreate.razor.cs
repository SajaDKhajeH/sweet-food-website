using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Web.Cms.Components.Pages.Platform;

public sealed partial class TenantCreate
{
    /// <summary>The kinds of sites that are no shop and are finished: one that is not would only ever say "coming soon".</summary>
    private static readonly Vertical[] OtherVerticals = [Vertical.Studio];

    private readonly Input _input = new();

    // The slug is checked while the form is filled in, and the database context does one thing at a time.
    private readonly SemaphoreSlim _database = new(1, 1);

    // Held by this page only: leaving it loses the password for good.
    private ProvisionedTenant? _created;
    private string _ownerMobile = string.Empty;
    private string? _freeHost;

    private string SlugHelp => _freeHost is null ? L["Cms.TenantNew.SlugHelp", Platform.Value.PlatformDomain] : L["Cms.TenantNew.SlugFree", _freeHost];

    public void Dispose() => _database.Dispose();

    protected override string? FieldOf(Error error) => error.Code switch
    {
        "platform.tenant.name_required" or "platform.tenant.name_too_long" => nameof(Input.Name),
        "platform.tenant.slug_invalid" or "platform.tenant.slug_reserved" or "platform.tenant.slug_taken" => nameof(Input.Slug),
        "identity.user.name_required" or "identity.user.name_too_long" => nameof(Input.OwnerName),
        "identity.user.mobile_invalid" or "identity.user.mobile_taken" => nameof(Input.OwnerMobile),
        _ => null,
    };

    private async Task CheckSlugAsync(string? slug)
    {
        _input.Slug = slug;
        _freeHost = null;
        if (IsSaving || string.IsNullOrWhiteSpace(slug))
        {
            return;
        }

        var result = await OneAtATimeAsync(() => Management.CheckSlugAsync(slug, CancellationToken.None));

        // Typed on, or sent, while this was being asked.
        if (IsSaving || _input.Slug != slug)
        {
            return;
        }

        if (result.IsSuccess)
        {
            _freeHost = result.Value;
        }
        else
        {
            // Said at the field; the user is still filling in the others.
            Errors.Set(nameof(Input.Slug), L[result.Error!.MessageKey]);
        }
    }

    private Task SaveAsync() => RunAsync(async () =>
    {
        // Finished even if the page is closed meanwhile: the user has pressed the button.
        var result = await OneAtATimeAsync(() => Management.CreateAsync(
            _input.Name, _input.Slug, _input.Vertical, _input.OwnerName, _input.OwnerMobile, CancellationToken.None));
        if (result.IsSuccess)
        {
            _ownerMobile = MobileNumber.TryNormalize(_input.OwnerMobile, out var mobile) ? mobile : string.Empty;
            _created = result.Value;
        }

        return result;
    });

    private async Task<Result<T>> OneAtATimeAsync<T>(Func<Task<Result<T>>> action)
    {
        await _database.WaitAsync();
        try
        {
            return await action();
        }
        finally
        {
            _database.Release();
        }
    }

    private sealed class Input
    {
        public string? Name { get; set; }

        public string? Slug { get; set; }

        public bool IsShop { get; set; } = true;

        /// <summary>Counts only for a shop.</summary>
        public bool SellsFabric { get; set; } = true;

        /// <summary>Counts only for a site that is not a shop.</summary>
        public Vertical OtherVertical { get; set; } = OtherVerticals[0];

        public Vertical Vertical => (IsShop, SellsFabric) switch
        {
            (false, _) => OtherVertical,
            (true, true) => Vertical.FabricShop,
            (true, false) => Vertical.GeneralShop,
        };

        public string? OwnerName { get; set; }

        public string? OwnerMobile { get; set; }
    }
}
