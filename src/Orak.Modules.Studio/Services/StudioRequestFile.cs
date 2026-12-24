using Orak.Modules.Studio.Domain;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Studio.Services;

/// <summary>Everything the staff sees of a request.</summary>
/// <param name="AssignedName">Null for nobody, and for an account that is gone.</param>
/// <param name="NextStatuses">Where the staff may move it.</param>
/// <param name="CanSendFilms">It has not ended.</param>
/// <param name="CanUseAutomation">The studio is connected to its automation system.</param>
/// <param name="OtherCount">How many other requests came from the same number.</param>
/// <param name="Staff">Whom it can be given to.</param>
/// <param name="LinkDays">What a new link starts with.</param>
/// <param name="Version">Sent back with every change, so that nobody overwrites what they did not see.</param>
public sealed record StudioRequestFile(
    Guid Id,
    string ReferenceCode,
    StudioRequestKind Kind,
    StudioRequestStatus Status,
    StudioRequestSource Source,
    string FullName,
    string Mobile,
    string? OfferingTitle,
    string? EventText,
    string? City,
    string? Message,
    Guid? AssignedTo,
    string? AssignedName,
    DateOnly? FollowUpOn,
    bool IsDue,
    DateTimeOffset CreatedAt,
    string? CreatedBy,
    IReadOnlyList<StudioRequestStatus> NextStatuses,
    bool CanSendFilms,
    AutomationState Automation,
    string? AutomationReference,
    bool CanUseAutomation,
    int OtherCount,
    IReadOnlyList<StaffMember> Staff,
    int LinkDays,
    IReadOnlyList<StudioRequestLink> Links,
    IReadOnlyList<StudioRequestStep> History,
    IReadOnlyList<StudioMessage> Messages,
    byte[] Version);

/// <param name="Address">For the customer; null while the studio has no domain.</param>
/// <param name="IsOver">Expired or taken back.</param>
public sealed record StudioRequestLink(
    Guid Id,
    string? Address,
    string Mobile,
    string? Message,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt,
    bool IsOver,
    int OpenCount,
    DateTimeOffset? LastOpenedAt,
    IReadOnlyList<StudioRequestLinkFilm> Films);

public sealed record StudioRequestLinkFilm(Guid FilmId, string Title, int ViewCount, DateTimeOffset? LastViewedAt);

/// <param name="By">Null for the customer or the system.</param>
public sealed record StudioRequestStep(StudioRequestEventKind Kind, string? Note, string? By, DateTimeOffset At);
