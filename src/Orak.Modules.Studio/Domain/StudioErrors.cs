using Orak.SharedKernel.Results;

namespace Orak.Modules.Studio.Domain;

internal static class StudioErrors
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    internal const string Field = "field";

    public static readonly Error Required = new Error("studio.required", "Studio.Error.Required");

    public static readonly Error TextTooLong = new Error("studio.text_too_long", "Studio.Error.TextTooLong");

    public static readonly Error SlugInvalid = new Error("studio.slug_invalid", "Studio.Error.SlugInvalid");

    public static readonly Error SlugTaken = new Error("studio.slug_taken", "Studio.Error.SlugTaken");

    public static readonly Error ChoiceInvalid = new Error("studio.choice_invalid", "Studio.Error.ChoiceInvalid");

    public static readonly Error ImageNotFound = new Error("studio.image_not_found", "Studio.Error.ImageNotFound");

    public static readonly Error NotFound = new Error("studio.not_found", "Studio.Error.NotFound");

    /// <summary>Somebody else saved it since it was opened.</summary>
    public static readonly Error Conflict = new Error("studio.conflict", "Studio.Error.Conflict");

    /// <summary>A published work without a picture has nothing to show.</summary>
    public static readonly Error ImageRequired = new Error("studio.portfolio.image_required", "Studio.Error.ImageRequired");

    public static readonly Error TooManyImages = new Error("studio.portfolio.too_many_images", "Studio.Error.TooManyImages");

    /// <summary>The site shows only films that are public.</summary>
    public static readonly Error FilmNotPublic = new Error("studio.film.not_public", "Studio.Error.FilmNotPublic");

    /// <summary>A page of the site shows it, so it stays public.</summary>
    public static readonly Error FilmIsOnSite = new Error("studio.film.on_site", "Studio.Error.FilmIsOnSite");

    public static readonly Error FilmMissing = new Error("studio.film.missing", "Studio.Error.FilmMissing");

    public static readonly Error FilmNotMp4 = new Error("studio.film.not_mp4", "Studio.Error.FilmNotMp4");

    /// <summary>Not every browser plays it.</summary>
    public static readonly Error FilmCodec = new Error("studio.film.codec", "Studio.Error.FilmCodec");

    public static readonly Error FilmTooLarge = new Error("studio.film.too_large", "Studio.Error.FilmTooLarge");

    public static readonly Error FilmSpaceFull = new Error("studio.film.space_full", "Studio.Error.FilmSpaceFull");

    public static readonly Error EmbedInvalid = new Error("studio.film.embed_invalid", "Studio.Error.EmbedInvalid");

    public static readonly Error AddressInvalid = new Error("studio.settings.address_invalid", "Studio.Error.AddressInvalid");

    public static readonly Error LinkDaysInvalid = new Error("studio.settings.link_days_invalid", "Studio.Error.LinkDaysInvalid");

    public static readonly Error FigureIncomplete = new Error("studio.settings.figure_incomplete", "Studio.Error.FigureIncomplete");

    public static readonly Error AutomationKeyInvalid = new Error("studio.settings.automation_key_invalid", "Studio.Error.AutomationKeyInvalid");

    /// <summary>The server does not know where the automation system is, or there is no key.</summary>
    public static readonly Error AutomationUnavailable =
        new Error("studio.settings.automation_unavailable", "Studio.Error.AutomationUnavailable");

    public static readonly Error CodeStaysHidden = new Error("studio.settings.code_stays_hidden", "Studio.Error.CodeStaysHidden");

    public static readonly Error MobileInvalid = new Error("studio.request.mobile_invalid", "Studio.Error.MobileInvalid");

    public static readonly Error FormExpired = new Error("studio.request.form_expired", "Studio.Error.FormExpired");

    public static readonly Error TooManyRequests = new Error("studio.request.too_many", "Studio.Error.TooManyRequests");

    public static readonly Error StatusNotPossible = new Error("studio.request.status_not_possible", "Studio.Error.StatusNotPossible");

    public static readonly Error PersonNotFound = new Error("studio.request.person_not_found", "Studio.Error.PersonNotFound");

    public static readonly Error DayInvalid = new Error("studio.request.day_invalid", "Studio.Error.DayInvalid");

    public static readonly Error FilmsRequired = new Error("studio.link.films_required", "Studio.Error.FilmsRequired");

    public static readonly Error LinkOver = new Error("studio.link.over", "Studio.Error.LinkOver");

    public static readonly Error CodeInvalid = new Error("studio.link.code_invalid", "Studio.Error.CodeInvalid");

    public static readonly Error CodeTooOften = new Error("studio.link.code_too_often", "Studio.Error.CodeTooOften");

    public static readonly Error CodeNotSent = new Error("studio.link.code_not_sent", "Studio.Error.CodeNotSent");

    internal static Error For(this Error error, string field) =>
        error with { Details = new Dictionary<string, string> { [Field] = field } };
}
