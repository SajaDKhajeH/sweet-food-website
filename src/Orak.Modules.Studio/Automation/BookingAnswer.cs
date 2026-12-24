namespace Orak.Modules.Studio.Automation;

/// <param name="IsKnown">False when the system did not answer, or not in a way that can be trusted: what was known before stays.</param>
/// <param name="Address">Null when nothing can be booked online.</param>
internal sealed record BookingAnswer(bool IsKnown, string? Address = null);
