namespace Orak.Modules.Shop.Persistence;

internal static class Collations
{
    /// <summary>
    /// Compares code by code. The collation of the database gives a half-space no weight, so it could not be replaced,
    /// and is several times slower at looking for a part of a text.
    /// </summary>
    public const string Binary = "Latin1_General_100_BIN2";
}
