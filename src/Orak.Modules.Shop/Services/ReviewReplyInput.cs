namespace Orak.Modules.Shop.Services;

/// <summary>What the shop answers to a review.</summary>
public sealed class ReviewReplyInput
{
    public const int TextMaxLength = 1000;

    /// <summary>Everybody reads it. Empty takes the last answer away.</summary>
    public string? Text { get; set; }
}
