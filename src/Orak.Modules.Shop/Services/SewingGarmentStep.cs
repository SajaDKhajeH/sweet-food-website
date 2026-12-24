using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <param name="Id">Of the step.</param>
/// <param name="Stage">What was reached.</param>
/// <param name="At">When.</param>
/// <param name="By">Who recorded it; null when the account does not exist any more.</param>
/// <param name="Note">For the buyer.</param>
/// <param name="Photos">Private images, in the order they are shown.</param>
/// <param name="Version">For <see cref="SewingStepInput.Version"/>.</param>
public sealed record SewingGarmentStep(
    Guid Id, SewingStage Stage, DateTimeOffset At, string? By, string? Note, IReadOnlyList<Guid> Photos, byte[] Version);
