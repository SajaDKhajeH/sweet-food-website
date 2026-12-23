namespace Orak.SharedKernel.Results;

/// <param name="Code">Stable <c>module.area.reason</c> code.</param>
/// <param name="MessageKey">Resource key of the user-facing message.</param>
public sealed record Error(string Code, string MessageKey, IReadOnlyDictionary<string, string>? Details = null)
{
    /// <summary>What else is wrong with the same form, so that everything can be corrected at once.</summary>
    public IReadOnlyList<Error> Others { get; init; } = [];
}
