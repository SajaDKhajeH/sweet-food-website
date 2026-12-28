using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>The form of a buyer (REVIEWS.md §4.6).</summary>
public sealed class ReviewInput
{
    public const int TextMaxLength = 1000;

    public const int NameMaxLength = 40;

    public const int MaxRating = 5;

    /// <summary>1 to <see cref="MaxRating"/>; the only thing that is required.</summary>
    public int? Rating { get; set; }

    /// <summary>Ignored where nobody is asked for it.</summary>
    public ReviewFit? Fit { get; set; }

    public string? Text { get; set; }

    /// <summary>Everybody reads it.</summary>
    public string? DisplayName { get; set; }
}
