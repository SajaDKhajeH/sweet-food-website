namespace Orak.Modules.Shop.Services;

/// <summary>Whether something is stuck in a shop. Nothing about its buyers or its money.</summary>
/// <param name="TenantId">Of the shop.</param>
/// <param name="Name">Of the shop, as the platform calls it.</param>
/// <param name="IsActive">Its site is public.</param>
/// <param name="FailedMessages">SMS that were given up lately.</param>
/// <param name="LateMessages">SMS that should have been sent long ago.</param>
/// <param name="UnclearPayments">Payments the gateway gave no clear answer about.</param>
/// <param name="LastOrderAt">Null when it has none.</param>
public sealed record ShopHealth(
    Guid TenantId,
    string Name,
    bool IsActive,
    int FailedMessages,
    int LateMessages,
    int UnclearPayments,
    DateTimeOffset? LastOrderAt);
