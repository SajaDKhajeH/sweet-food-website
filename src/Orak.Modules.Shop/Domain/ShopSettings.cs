using Orak.Modules.Shop.Payments;
using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>The settings only a shop has. One row per tenant, created with it.</summary>
internal sealed class ShopSettings : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public string? HeroTitle { get; private set; }

    public string? HeroText { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? HeroMediaId { get; private set; }

    /// <summary>While false, the shop is a catalogue: prices without a cart (SHOP.md §3).</summary>
    public bool IsOnlineOrderingEnabled { get; private set; }

    /// <summary>What the payment gateway knows the shop by, encrypted; never shown again after it was entered.</summary>
    public string? GatewayCredentialsProtected { get; private set; }

    /// <summary>An <see cref="Payments.InstallmentCredentials"/> for SnappPay, encrypted; never shown again.</summary>
    public string? SnappPayCredentialsProtected { get; private set; }

    /// <summary>Whether buyers can choose SnappPay. A payment that began before is finished either way.</summary>
    public bool OffersSnappPay { get; private set; }

    /// <summary>An <see cref="Payments.InstallmentCredentials"/> for Digipay, encrypted; never shown again.</summary>
    public string? DigipayCredentialsProtected { get; private set; }

    /// <summary>Whether buyers can choose Digipay. A payment that began before is finished either way.</summary>
    public bool OffersDigipay { get; private set; }

    /// <summary>The number of the trust badge; together with <see cref="ENamadCode"/> or not at all.</summary>
    public string? ENamadId { get; private set; }

    public string? ENamadCode { get; private set; }

    /// <summary>What e-Namad gives before the badge, to see that the domain belongs to whoever asks for it.</summary>
    public string? ENamadProof { get; private set; }

    /// <summary>
    /// The code of a sign-in stands on the page instead of being sent. Counts only where
    /// <see cref="Services.LoginCodeDelivery.CanBeShown"/> says so.
    /// </summary>
    public bool ShowsLoginCode { get; private set; }

    /// <summary>A colour with this much or less is low on stock; null when nobody is to be told.</summary>
    public decimal? LowStockQuantity { get; private set; }

    /// <summary>
    /// What a buyer pays at once for what is sewn to measure, in percent; null while everything is paid at once (ADR-0026).
    /// Only of a shop for clothing.
    /// </summary>
    public int? DepositPercent { get; private set; }

    /// <summary>Whether visitors can leave their number for a size that is sold out. Counts only in a shop for clothing.</summary>
    public bool OffersStockAlerts { get; private set; } = true;

    /// <summary>Whether buyers can write reviews and visitors see them. Switched off, none of them is deleted.</summary>
    public bool OffersReviews { get; private set; } = true;

    public byte[] RowVersion { get; private set; } = [];

    /// <summary>Everything except the credentials.</summary>
    internal void Apply(ShopSettingsValues values)
    {
        HeroTitle = values.HeroTitle;
        HeroText = values.HeroText;
        HeroMediaId = values.HeroMediaId;
        ENamadId = values.ENamadId;
        ENamadCode = values.ENamadCode;
        ENamadProof = values.ENamadProof;
        IsOnlineOrderingEnabled = values.IsOnlineOrderingEnabled;
        ShowsLoginCode = values.ShowsLoginCode;
        LowStockQuantity = values.LowStockQuantity;
        DepositPercent = values.DepositPercent;
        OffersStockAlerts = values.OffersStockAlerts;
        OffersReviews = values.OffersReviews;
        OffersSnappPay = values.SnappPay.IsOffered;
        OffersDigipay = values.Digipay.IsOffered;
    }

    internal void SetGatewayCredentials(string? encrypted, OnlinePaymentMethod method = OnlinePaymentMethod.Card)
    {
        switch (method)
        {
            case OnlinePaymentMethod.SnappPay:
                SnappPayCredentialsProtected = encrypted;
                break;
            case OnlinePaymentMethod.Digipay:
                DigipayCredentialsProtected = encrypted;
                break;
            default:
                GatewayCredentialsProtected = encrypted;
                break;
        }
    }

    internal string? CredentialsOf(OnlinePaymentMethod method) => method switch
    {
        OnlinePaymentMethod.SnappPay => SnappPayCredentialsProtected,
        OnlinePaymentMethod.Digipay => DigipayCredentialsProtected,
        _ => GatewayCredentialsProtected,
    };

    /// <summary>What the owner wants and has the codes for; the server needs the gateway, too.</summary>
    internal bool Offers(OnlinePaymentMethod method) => CredentialsOf(method) is not null && method switch
    {
        OnlinePaymentMethod.SnappPay => OffersSnappPay,
        OnlinePaymentMethod.Digipay => OffersDigipay,
        _ => true,
    };
}
