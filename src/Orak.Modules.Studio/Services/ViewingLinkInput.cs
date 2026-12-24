namespace Orak.Modules.Studio.Services;

/// <summary>The form of a new viewing link.</summary>
public sealed class ViewingLinkInput
{
    public const int MaxFilms = 20;

    /// <summary>In the order they are shown.</summary>
    public IReadOnlyList<Guid> FilmIds { get; set; } = [];

    /// <summary>How long it works, as typed.</summary>
    public string? Days { get; set; }

    /// <summary>What the studio says to the customer above the films.</summary>
    public string? Message { get; set; }

    /// <summary>Whether the customer gets the address by SMS.</summary>
    public bool SendsSms { get; set; } = true;
}
