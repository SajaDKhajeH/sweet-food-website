namespace Orak.Modules.Studio.Automation;

/// <summary>The system a studio runs its work with: customers, projects and money (STUDIO.md §6).</summary>
internal interface IAutomationSystem
{
    /// <summary>Hands a request over. The same one may come again after a lost answer.</summary>
    /// <param name="key">What it knows the studio by.</param>
    /// <param name="lead">The request.</param>
    /// <param name="ct">Cancels the operation.</param>
    Task<AutomationAnswer> SendAsync(string key, AutomationLead lead, CancellationToken ct);

    /// <summary>Asks where customers of the studio book their appointments.</summary>
    /// <param name="key">What it knows the studio by.</param>
    /// <param name="ct">Cancels the operation.</param>
    Task<BookingAnswer> GetBookingAsync(string key, CancellationToken ct);
}
