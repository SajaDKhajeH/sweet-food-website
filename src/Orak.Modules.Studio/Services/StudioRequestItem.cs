using Orak.Modules.Studio.Domain;

namespace Orak.Modules.Studio.Services;

/// <summary>A row of the list of requests.</summary>
/// <param name="AssignedTo">The name of who takes care of it.</param>
/// <param name="IsDue">The day of the follow-up has come.</param>
/// <param name="FirstOpenedAt">When the customer first opened a link of it.</param>
public sealed record StudioRequestItem(
    Guid Id,
    string ReferenceCode,
    StudioRequestKind Kind,
    StudioRequestStatus Status,
    StudioRequestSource Source,
    string FullName,
    string Mobile,
    string? OfferingTitle,
    string? EventText,
    string? AssignedTo,
    DateOnly? FollowUpOn,
    bool IsDue,
    DateTimeOffset? FirstOpenedAt,
    DateTimeOffset CreatedAt);
