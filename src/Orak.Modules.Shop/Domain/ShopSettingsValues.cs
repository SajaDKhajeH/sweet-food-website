namespace Orak.Modules.Shop.Domain;

/// <summary>Validated and normalized; only <see cref="Services.ShopSettingsValidator"/> makes them from input.</summary>
/// <param name="HeroTitle">On the home page.</param>
/// <param name="HeroText">On the home page.</param>
/// <param name="HeroMediaId">On the home page.</param>
/// <param name="ENamadId">Digits.</param>
/// <param name="ENamadCode">Latin letters and digits; given exactly when the id is.</param>
/// <param name="ENamadProof">Latin letters, digits and hyphens.</param>
/// <param name="IsOnlineOrderingEnabled">What the owner wants; the service checks whether it is possible.</param>
/// <param name="ShowsLoginCode">What the owner wants; the service checks whether this server allows it.</param>
/// <param name="LowStockQuantity">Null for no warning.</param>
/// <param name="DepositPercent">Null while everything is paid at once.</param>
/// <param name="OffersStockAlerts">Whether visitors can leave their number for a size that is sold out.</param>
/// <param name="OffersReviews">Whether buyers can write reviews and visitors see them.</param>
/// <param name="MerchantCode">A new one, not encrypted; null keeps the stored one.</param>
/// <param name="SnappPay">Pay in instalments.</param>
/// <param name="Digipay">Pay in instalments.</param>
internal sealed record ShopSettingsValues(
    string? HeroTitle,
    string? HeroText,
    Guid? HeroMediaId,
    string? ENamadId,
    string? ENamadCode,
    string? ENamadProof,
    bool IsOnlineOrderingEnabled,
    bool ShowsLoginCode,
    decimal? LowStockQuantity,
    int? DepositPercent,
    bool OffersStockAlerts,
    bool OffersReviews,
    string? MerchantCode,
    InstallmentValues SnappPay,
    InstallmentValues Digipay)
{
    /// <summary>The secret stays out of logs.</summary>
    public override string ToString() => nameof(ShopSettingsValues);
}
