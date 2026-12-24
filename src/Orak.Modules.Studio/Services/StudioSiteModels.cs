using Orak.Modules.Media.Services;

namespace Orak.Modules.Studio.Services;

/// <summary>What nearly every page of the site needs.</summary>
/// <param name="BookingAddress">On another site; null when there is nowhere to book an appointment.</param>
public sealed record StudioFrame(string? BookingAddress, IReadOnlyList<StudioLinkTo> Offerings, bool HasPortfolio, bool HasAbout);

public sealed record StudioLinkTo(string Title, string Slug);

public sealed record StudioHome(
    string? HeroTitle,
    string? HeroText,
    MediaImage? HeroImage,
    IReadOnlyList<StudioFigure> Figures,
    IReadOnlyList<OfferingCard> Offerings,
    IReadOnlyList<WorkCard> Works,
    PublicFilm? Showreel,
    IReadOnlyList<TestimonialCard> Testimonials,
    IReadOnlyList<QuestionAnswer> Questions);

public sealed record OfferingCard(Guid Id, string Title, string Slug, string? Summary, string? PriceText, MediaImage? Image);

public sealed record OfferingDetails(
    Guid Id,
    string Title,
    string Slug,
    string? Summary,
    string? BodyHtml,
    string? PriceText,
    MediaImage? Image,
    IReadOnlyList<WorkCard> Works,
    string? SeoTitle,
    string? SeoDescription);

public sealed record WorkCard(
    string Title, string Slug, string? OfferingTitle, string? Place, MediaImage? Image, int ImageCount, bool HasFilm);

/// <param name="Offerings">Those that have works, to choose from.</param>
/// <param name="Offering">The chosen one.</param>
public sealed record WorkPage(IReadOnlyList<WorkCard> Items, int TotalCount, IReadOnlyList<StudioLinkTo> Offerings, StudioLinkTo? Offering);

public sealed record WorkDetails(
    string Title,
    string Slug,
    StudioLinkTo? Offering,
    string? Summary,
    string? BodyHtml,
    string? Place,
    string? DateText,
    PublicFilm? Film,
    IReadOnlyList<MediaImage> Images,
    IReadOnlyList<WorkCard> More,
    string? SeoTitle,
    string? SeoDescription);

/// <summary>A film that every visitor may see.</summary>
/// <param name="Player">The address of the player at a video service; null for a file of ours.</param>
public sealed record PublicFilm(Guid Id, string Title, string? Description, int? DurationSeconds, MediaImage? Cover, string? Player);

public sealed record TestimonialCard(string Author, string? Occasion, string Body);

public sealed record QuestionAnswer(string Question, string Answer);

/// <param name="BodyHtml">Sanitized.</param>
public sealed record StudioAbout(string? BodyHtml, MediaImage? Image, IReadOnlyList<StudioFigure> Figures, IReadOnlyList<TeamMemberCard> Team);

public sealed record TeamMemberCard(string Name, string? Role, MediaImage? Photo);
