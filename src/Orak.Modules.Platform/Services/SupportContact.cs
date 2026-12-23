namespace Orak.Modules.Platform.Services;

/// <summary>Where the people of a tenant ask when the help did not answer. At least one of the two is there.</summary>
/// <param name="Phone">Eleven digits, a mobile or a landline.</param>
/// <param name="Link">An https address in a messenger.</param>
public sealed record SupportContact(string? Phone, string? Link);
