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

    public string? ENamadId { get; set; }

    public string? ENamadCode { get; set; }

    public bool IsOnlineOrderingEnabled { get; set; }

    public bool ShowsLoginCode { get; set; }

    /// <summary>Whether this server allows that. Ignored when saving.</summary>
    public bool CanShowLoginCode { get; set; }

    /// <summary>A colour with this much or less is low on stock; empty for no warning.</summary>
    public string? LowStockQuantity { get; set; }

    /// <summary>Of the row that was read.</summary>
    public byte[]? Version { get; set; }
}
