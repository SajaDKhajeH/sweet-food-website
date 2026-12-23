namespace Orak.SharedKernel.Security;

/// <summary>One limit of a <see cref="SendCounter"/>.</summary>
/// <param name="Key">What is counted, such as a number or a client address.</param>
/// <param name="Limit">How many are allowed within <paramref name="Window"/>.</param>
/// <param name="Window">Moves along with the clock.</param>
public sealed record SendBudget(string Key, int Limit, TimeSpan Window);
