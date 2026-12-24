namespace Orak.Modules.Studio.Services;

/// <summary>How many requests are in each part of the work.</summary>
public sealed record StudioRequestCounts(int New, int Open, int Mine, int Due, int Unassigned, int All);
