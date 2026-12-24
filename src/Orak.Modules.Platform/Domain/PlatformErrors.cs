using Orak.SharedKernel.Results;

namespace Orak.Modules.Platform.Domain;

internal static class PlatformErrors
{
    public static readonly Error SlugInvalid = new Error("platform.tenant.slug_invalid", "Platform.Tenant.SlugInvalid");

    public static readonly Error SlugReserved = new Error("platform.tenant.slug_reserved", "Platform.Tenant.SlugReserved");

    public static readonly Error SlugTaken = new Error("platform.tenant.slug_taken", "Platform.Tenant.SlugTaken");

    public static readonly Error SlugFixed = new Error("platform.tenant.slug_fixed", "Platform.Tenant.SlugFixed");

    public static readonly Error TenantNotFound = new Error("platform.tenant.not_found", "Platform.Tenant.NotFound");

    public static readonly Error DomainInvalid = new Error("platform.domain.invalid", "Platform.Domain.Invalid");

    public static readonly Error DomainOnPlatform = new Error("platform.domain.on_platform", "Platform.Domain.OnPlatform");

    public static readonly Error DomainTaken = new Error("platform.domain.taken", "Platform.Domain.Taken");

    public static readonly Error NameRequired = new Error("platform.tenant.name_required", "Platform.Tenant.NameRequired");

    public static readonly Error NameTooLong = new Error("platform.tenant.name_too_long", "Platform.Tenant.NameTooLong");

    public static readonly Error ReasonRequired = new Error("platform.tenant.reason_required", "Platform.Tenant.ReasonRequired");

    public static readonly Error ReasonTooLong = new Error("platform.tenant.reason_too_long", "Platform.Tenant.ReasonTooLong");

    public static readonly Error TenantInvalidTransition =
        new Error("platform.tenant.invalid_transition", "Platform.Tenant.InvalidTransition");

    public static readonly Error FooterCreditTextInvalid =
        new Error("platform.settings.footer_credit_text_invalid", "Platform.Settings.FooterCreditTextInvalid");

    public static readonly Error FooterCreditLinkInvalid =
        new Error("platform.settings.footer_credit_link_invalid", "Platform.Settings.FooterCreditLinkInvalid");

    public static readonly Error SupportPhoneInvalid =
        new Error("platform.settings.support_phone_invalid", "Platform.Settings.SupportPhoneInvalid");

    public static readonly Error SupportLinkInvalid =
        new Error("platform.settings.support_link_invalid", "Platform.Settings.SupportLinkInvalid");

    public static readonly Error SettingsConflict = new Error("platform.settings.conflict", "Platform.Settings.Conflict");

    public static readonly Error SubscriptionInvalidTransition =
        new Error("platform.subscription.invalid_transition", "Platform.Subscription.InvalidTransition");
}
