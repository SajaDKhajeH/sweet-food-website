using Orak.SharedKernel.Results;

namespace Orak.Modules.Platform.Domain;

internal static class PlatformErrors
{
    public static readonly Error SlugInvalid = new Error("platform.tenant.slug_invalid", "Platform.Tenant.SlugInvalid");

    public static readonly Error SlugReserved = new Error("platform.tenant.slug_reserved", "Platform.Tenant.SlugReserved");

    public static readonly Error NameRequired = new Error("platform.tenant.name_required", "Platform.Tenant.NameRequired");

    public static readonly Error NameTooLong = new Error("platform.tenant.name_too_long", "Platform.Tenant.NameTooLong");

    public static readonly Error TenantInvalidTransition =
        new Error("platform.tenant.invalid_transition", "Platform.Tenant.InvalidTransition");

    public static readonly Error SubscriptionInvalidTransition =
        new Error("platform.subscription.invalid_transition", "Platform.Subscription.InvalidTransition");
}
