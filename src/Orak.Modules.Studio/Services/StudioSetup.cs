namespace Orak.Modules.Studio.Services;

/// <summary>What a new studio still has to do, for the list on its dashboard.</summary>
public sealed record StudioSetup(
    bool HasOffering, bool HasWork, bool HasFilm, bool HasHero, bool HasAbout, bool HasTestimonial, bool HasQuestion, bool GetsMessages)
{
    public bool IsComplete => HasOffering && HasWork && HasFilm && HasHero && HasAbout && HasTestimonial && HasQuestion && GetsMessages;
}
