using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <param name="Stage">What was reached.</param>
/// <param name="At">When.</param>
/// <param name="Note">Of the shop.</param>
/// <param name="Photos">For <see cref="SewingReader.OpenPhotoAsync"/>, in the order they are shown.</param>
public sealed record BuyerSewingStep(SewingStage Stage, DateTimeOffset At, string? Note, IReadOnlyList<Guid> Photos);
