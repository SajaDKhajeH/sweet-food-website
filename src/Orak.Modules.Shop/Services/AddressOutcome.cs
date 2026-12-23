using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>Saved when there is neither.</summary>
/// <param name="Refusal">Why it cannot be saved, whatever is typed.</param>
/// <param name="Errors">By the property of the input.</param>
public sealed record AddressOutcome(Error? Refusal = null, IReadOnlyDictionary<string, Error>? Errors = null)
{
    public bool IsSaved => Refusal is null && Errors is null;
}
