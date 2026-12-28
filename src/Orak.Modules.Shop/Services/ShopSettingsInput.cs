namespace Orak.Modules.Shop.Services;

/// <summary>The form of the shop settings, as typed.</summary>
public sealed class ShopSettingsInput
{
    public const int NameMaxLength = CatalogFields.NameMaxLength;
    public const int TextMaxLength = CatalogFields.TextMaxLength;
    public const int CodeMaxLength = 100;

    public string? HeroTitle { get; set; }

    public string? HeroText { get; set; }

    public Guid? HeroMediaId { get; set; }

    /// <summary>A new one; empty keeps the stored one, which is never read back.</summary>
    public string? MerchantCode { get; set; }

    /// <summary>Whether one is stored. Ignored when saving.</summary>
    public bool HasMerchantCode { get; set; }

    /// <summary>Forgets the stored one.</summary>
    public bool RemoveMerchantCode { get; set; }

    public InstallmentInput SnappPay { get; set; } = new();

    public InstallmentInput Digipay { get; set; } = new();

    public string? ENamadId { get; set; }

    public string? ENamadCode { get; set; }

    /// <summary>The code, or the whole meta tag or file name it came in.</summary>
    public string? ENamadProof { get; set; }

    public bool IsOnlineOrderingEnabled { get; set; }

    public bool ShowsLoginCode { get; set; }

    /// <summary>Whether this server allows that. Ignored when saving.</summary>
    public bool CanShowLoginCode { get; set; }

    /// <summary>A colour with this much or less is low on stock; empty for no warning.</summary>
    public string? LowStockQuantity { get; set; }

    /// <summary>Whether a part is enough at first for what is sewn to measure. Only in a shop for clothing, like the next two.</summary>
    public bool TakesDeposit { get; set; }

    /// <summary>In percent. Counts only with <see cref="TakesDeposit"/>.</summary>
    public string? DepositPercent { get; set; }

    /// <summary>Whether visitors can leave their number for a size that is sold out.</summary>
    public bool OffersStockAlerts { get; set; } = true;

    /// <summary>Whether buyers can write reviews and visitors see them.</summary>
    public bool OffersReviews { get; set; } = true;

    /// <summary>Of the row that was read.</summary>
    public byte[]? Version { get; set; }
}
