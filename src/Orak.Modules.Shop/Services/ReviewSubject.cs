using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>What a buyer writes about.</summary>
/// <param name="Name">As it was bought.</param>
/// <param name="Image">Of today.</param>
/// <param name="Slug">Null when visitors cannot open the product any more.</param>
/// <param name="SaleUnit">Fabric is asked about in other words.</param>
/// <param name="AsksFit">It has a size.</param>
/// <param name="SuggestedName">The first name of the recipient; the buyer may write anything else.</param>
/// <param name="Review">Null until there is one.</param>
public sealed record ReviewSubject(
    GoodsName Name, MediaImage? Image, string? Slug, SaleUnit SaleUnit, bool AsksFit, string SuggestedName, OwnReview? Review);
