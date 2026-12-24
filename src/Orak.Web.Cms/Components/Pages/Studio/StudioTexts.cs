using Microsoft.Extensions.Localization;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Studio;

/// <summary>What the choices and events of a studio are called.</summary>
internal static class StudioTexts
{
    public static string For(IStringLocalizer<SharedResource> localizer, StudioRequestKind kind) => kind switch
    {
        StudioRequestKind.Samples => localizer["Studio.Request.Kind.Samples"],
        StudioRequestKind.Consultation => localizer["Studio.Request.Kind.Consultation"],
        _ => throw Unnamed(kind),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, StudioRequestStatus status) => status switch
    {
        StudioRequestStatus.New => localizer["Cms.Requests.Status.New"],
        StudioRequestStatus.InProgress => localizer["Cms.Requests.Status.InProgress"],
        StudioRequestStatus.SamplesSent => localizer["Cms.Requests.Status.SamplesSent"],
        StudioRequestStatus.Won => localizer["Cms.Requests.Status.Won"],
        StudioRequestStatus.Lost => localizer["Cms.Requests.Status.Lost"],
        StudioRequestStatus.Spam => localizer["Cms.Requests.Status.Spam"],
        _ => throw Unnamed(status),
    };

    public static StatusTone ToneOf(StudioRequestStatus status) => status switch
    {
        StudioRequestStatus.New => StatusTone.Action,
        StudioRequestStatus.InProgress => StatusTone.Moving,
        StudioRequestStatus.SamplesSent => StatusTone.Waiting,
        StudioRequestStatus.Won => StatusTone.Done,
        _ => StatusTone.Off,
    };

    /// <returns>The verb for the button that moves a request there.</returns>
    public static string MoveTo(IStringLocalizer<SharedResource> localizer, StudioRequestStatus status) => status switch
    {
        StudioRequestStatus.New => localizer["Cms.Requests.Move.New"],
        StudioRequestStatus.InProgress => localizer["Cms.Requests.Move.InProgress"],
        StudioRequestStatus.Won => localizer["Cms.Requests.Move.Won"],
        StudioRequestStatus.Lost => localizer["Cms.Requests.Move.Lost"],
        StudioRequestStatus.Spam => localizer["Cms.Requests.Move.Spam"],
        _ => throw Unnamed(status),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, StudioRequestSource source) => source switch
    {
        StudioRequestSource.Site => localizer["Cms.Requests.Source.Site"],
        StudioRequestSource.Phone => localizer["Cms.Requests.Source.Phone"],
        StudioRequestSource.InPerson => localizer["Cms.Requests.Source.InPerson"],
        StudioRequestSource.SocialNetwork => localizer["Cms.Requests.Source.SocialNetwork"],
        _ => throw Unnamed(source),
    };

    /// <summary>A step in the history, as a sentence.</summary>
    public static string For(IStringLocalizer<SharedResource> localizer, StudioRequestStep step) => step.Kind switch
    {
        StudioRequestEventKind.StatusChanged when Enum.TryParse<StudioRequestStatus>(step.Note, out var status) && Enum.IsDefined(status) =>
            localizer["Cms.Requests.Step.StatusChanged", For(localizer, status)],
        StudioRequestEventKind.StatusChanged => localizer["Cms.Requests.Step.StatusChanged", step.Note ?? string.Empty],
        StudioRequestEventKind.Assigned when step.Note is null => localizer["Cms.Requests.Step.Unassigned"],
        StudioRequestEventKind.Assigned => localizer["Cms.Requests.Step.Assigned", FaDigits.ToPersian(step.Note)],
        StudioRequestEventKind.FollowUpSet when step.Note is null => localizer["Cms.Requests.Step.FollowUpRemoved"],
        StudioRequestEventKind.FollowUpSet => localizer["Cms.Requests.Step.FollowUpSet", step.Note],
        StudioRequestEventKind.Note => localizer["Cms.Requests.Note"],
        StudioRequestEventKind.LinkCreated => localizer["Cms.Requests.Step.LinkCreated"],
        StudioRequestEventKind.LinkExtended => localizer["Cms.Requests.Step.LinkExtended"],
        StudioRequestEventKind.LinkRevoked => localizer["Cms.Requests.Step.LinkRevoked"],
        StudioRequestEventKind.LinkOpened => localizer["Cms.Requests.Step.LinkOpened"],
        StudioRequestEventKind.ContactCorrected => localizer["Cms.Requests.Step.ContactCorrected"],
        _ => throw Unnamed(step.Kind),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, StudioMessageKind kind) => kind switch
    {
        StudioMessageKind.NewToStaff => localizer["Cms.Requests.Message.NewToStaff"],
        StudioMessageKind.Received => localizer["Cms.Requests.Message.Received"],
        StudioMessageKind.Link => localizer["Cms.Requests.Message.Link"],
        StudioMessageKind.Assigned => localizer["Cms.Requests.Message.Assigned"],
        _ => throw Unnamed(kind),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, AutomationState state) => state switch
    {
        AutomationState.NotSent => localizer["Cms.Requests.Automation.NotSent"],
        AutomationState.Pending => localizer["Cms.Requests.Automation.Pending"],
        AutomationState.Sent => localizer["Cms.Requests.Automation.Sent"],
        AutomationState.Failed => localizer["Cms.Requests.Automation.Failed"],
        _ => throw Unnamed(state),
    };

    public static StatusTone ToneOf(AutomationState state) => state switch
    {
        AutomationState.Pending => StatusTone.Waiting,
        AutomationState.Sent => StatusTone.Done,
        AutomationState.Failed => StatusTone.Problem,
        _ => StatusTone.Off,
    };

    public static StatusTone ToneOf(OutboxStatus status) => status switch
    {
        OutboxStatus.Sent => StatusTone.Done,
        OutboxStatus.Failed => StatusTone.Problem,
        _ => StatusTone.Waiting,
    };

    /// <returns>Such as "3:07", in Persian digits.</returns>
    public static string Duration(int seconds)
    {
        var length = TimeSpan.FromSeconds(seconds);
        return FaDigits.ToPersian(length.ToString(length.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", System.Globalization.CultureInfo.InvariantCulture));
    }

    private static ArgumentOutOfRangeException Unnamed(object value) => new(nameof(value), value, "Without a name.");
}
