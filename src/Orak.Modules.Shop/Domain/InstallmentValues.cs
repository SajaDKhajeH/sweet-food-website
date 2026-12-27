using Orak.Modules.Shop.Payments;

namespace Orak.Modules.Shop.Domain;

/// <summary>What the owner wants of one way to pay in instalments.</summary>
/// <param name="IsOffered">The service checks whether it is possible.</param>
/// <param name="Credentials">New ones; null keeps the stored ones.</param>
internal sealed record InstallmentValues(bool IsOffered, InstallmentCredentials? Credentials);
