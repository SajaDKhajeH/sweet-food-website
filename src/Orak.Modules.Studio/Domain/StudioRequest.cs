using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>Somebody who wants to see samples or to be called (STUDIO.md §4).</summary>
internal sealed class StudioRequest : Entity, ITenantOwned
{
    private StudioRequest()
    {
    }

    /// <param name="formId">Of the form it came with, so that the same one counts once.</param>
    public StudioRequest(
        Guid formId, string referenceCode, StudioRequestSource source, StudioRequestValues values, string? ipHash, AutomationState automation)
    {
        FormId = formId;
        ReferenceCode = referenceCode;
        Source = source;
        Status = StudioRequestStatus.New;
        IpHash = ipHash;
        Automation = automation;
        Kind = values.Kind;
        FullName = values.FullName;
        Mobile = values.Mobile;
        OfferingId = values.OfferingId;
        OfferingTitle = values.OfferingTitle;
        EventText = values.EventText;
        City = values.City;
        Message = values.Message;
    }

    public Guid TenantId { get; private set; }

    public Guid FormId { get; private set; }

    public string ReferenceCode { get; private set; } = string.Empty;

    public StudioRequestKind Kind { get; private set; }

    public StudioRequestSource Source { get; private set; }

    public StudioRequestStatus Status { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    /// <summary>Canonical <c>09xxxxxxxxx</c>.</summary>
    public string Mobile { get; private set; } = string.Empty;

    public Guid? OfferingId { get; private set; }

    /// <summary>As it was called then.</summary>
    public string? OfferingTitle { get; private set; }

    public string? EventText { get; private set; }

    public string? City { get; private set; }

    public string? Message { get; private set; }

    /// <summary>The account of the person who takes care of it.</summary>
    public Guid? AssignedTo { get; private set; }

    /// <summary>The day somebody should do something about it again, in Tehran.</summary>
    public DateOnly? FollowUpOn { get; private set; }

    public string? IpHash { get; private set; }

    public AutomationState Automation { get; private set; }

    public int AutomationAttempts { get; private set; }

    public DateTimeOffset? AutomationNextAt { get; private set; }

    /// <summary>What the automation system calls it.</summary>
    public string? AutomationReference { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    /// <summary>Nothing more is expected.</summary>
    public static bool IsEnded(StudioRequestStatus status) =>
        status is StudioRequestStatus.Won or StudioRequestStatus.Lost or StudioRequestStatus.Spam;

    /// <summary>Whether the staff may move it there by hand.</summary>
    public static bool CanMove(StudioRequestStatus from, StudioRequestStatus to) => (from, to) switch
    {
        (StudioRequestStatus.Spam, StudioRequestStatus.New) => true,
        (StudioRequestStatus.Spam, _) => false,
        (_, StudioRequestStatus.New) => false,
        (StudioRequestStatus.Won or StudioRequestStatus.Lost, StudioRequestStatus.InProgress) => true,
        (StudioRequestStatus.Won or StudioRequestStatus.Lost, _) => false,
        (StudioRequestStatus.New, _) => to != StudioRequestStatus.SamplesSent,
        _ => from != to && to is not (StudioRequestStatus.SamplesSent),
    };

    internal void MoveTo(StudioRequestStatus status)
    {
        Status = status;
        if (IsEnded(status))
        {
            FollowUpOn = null;
        }
    }

    internal void AssignTo(Guid? userId) => AssignedTo = userId;

    internal void FollowUp(DateOnly? day) => FollowUpOn = day;

    internal void Correct(string fullName, string mobile) => (FullName, Mobile) = (fullName, mobile);

    internal void QueueForAutomation(DateTimeOffset now) =>
        (Automation, AutomationAttempts, AutomationNextAt) = (AutomationState.Pending, 0, now);

    internal void AutomationTook(string? reference) =>
        (Automation, AutomationNextAt, AutomationReference) = (AutomationState.Sent, null, reference);

    /// <param name="nextAt">Null when it is given up.</param>
    internal void AutomationFailed(DateTimeOffset? nextAt)
    {
        AutomationAttempts++;
        AutomationNextAt = nextAt;
        Automation = nextAt is null ? AutomationState.Failed : AutomationState.Pending;
    }
}
