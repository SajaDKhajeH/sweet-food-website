namespace Orak.Modules.Studio.Automation;

/// <summary>A request as the automation system gets it: the body of the call, whose field names are a contract.</summary>
/// <param name="Id">Never changes, so that it is not taken twice.</param>
internal sealed record AutomationLead(
    Guid Id,
    string ReferenceCode,
    string Kind,
    string Source,
    string FullName,
    string Mobile,
    string? Service,
    string? EventDate,
    string? City,
    string? Message,
    DateTimeOffset CreatedAt);
