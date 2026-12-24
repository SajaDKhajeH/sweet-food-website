namespace Orak.Modules.Studio.Services;

/// <summary>A link before the code is entered: nothing about the films, and little about the customer.</summary>
/// <param name="IsOver">It has expired or was taken back.</param>
/// <param name="MobileEnd">The last digits of the number that gets the code.</param>
/// <param name="CodeTimeLeft">Of the code that was sent; zero when there is none.</param>
/// <param name="ShownCode">Only on a test site.</param>
public sealed record ViewingDoor(
    bool IsOver, string MobileEnd, int FilmCount, DateTimeOffset ExpiresAt, TimeSpan CodeTimeLeft, string? ShownCode);

/// <summary>What is behind the code.</summary>
/// <param name="Mobile">Stands over the films.</param>
/// <param name="Message">What the studio says to the customer.</param>
public sealed record ViewingRoom(
    string CustomerName, string Mobile, string? Message, DateTimeOffset ExpiresAt, IReadOnlyList<ViewingFilm> Films);

/// <param name="Player">The address of the player at a video service; null for a file of ours.</param>
public sealed record ViewingFilm(
    Guid Id, string Title, string? Description, string? OfferingTitle, int? DurationSeconds, Media.Services.MediaImage? Cover, string? Player);

/// <param name="Ticket">For the cookie; it opens this link only, for this number.</param>
/// <param name="ExpiresAt">When the link ends.</param>
public sealed record ViewingPass(string Ticket, DateTimeOffset ExpiresAt);
