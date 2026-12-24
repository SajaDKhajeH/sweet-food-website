namespace Orak.Modules.Shop.Domain;

/// <summary>
/// How far a garment is that is sewn to the measures of its buyer (SHOP.md §12.5). They lie within
/// <see cref="OrderStatus.Preparing"/>. A shop may leave one out, above all the fitting.
/// </summary>
public enum SewingStage
{
    Cutting = 1,
    Sewing = 2,
    Fitting = 3,
    Ready = 4,
}
