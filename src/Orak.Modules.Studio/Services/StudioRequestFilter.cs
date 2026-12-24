using Orak.Modules.Studio.Domain;

namespace Orak.Modules.Studio.Services;

/// <param name="Search">Part of a name or of the code, or a whole mobile number.</param>
/// <param name="Queue">Which part of the work.</param>
/// <param name="Status">Null for every status.</param>
/// <param name="Kind">Null for both.</param>
/// <param name="AssignedTo">Null for everybody.</param>
public sealed record StudioRequestFilter(
    string? Search = null,
    StudioRequestQueue Queue = StudioRequestQueue.All,
    StudioRequestStatus? Status = null,
    StudioRequestKind? Kind = null,
    Guid? AssignedTo = null);
