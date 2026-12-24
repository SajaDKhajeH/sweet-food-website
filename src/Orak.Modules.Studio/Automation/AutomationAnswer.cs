namespace Orak.Modules.Studio.Automation;

/// <param name="IsTaken">It has the request.</param>
/// <param name="Reference">What it calls it, if it says so.</param>
internal sealed record AutomationAnswer(bool IsTaken, string? Reference = null);
