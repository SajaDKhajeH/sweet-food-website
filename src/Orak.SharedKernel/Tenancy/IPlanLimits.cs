namespace Orak.SharedKernel.Tenancy;

/// <summary>What the plan of the current tenant allows; implemented by Platform for the modules that enforce it.</summary>
public interface IPlanLimits
{
    /// <param name="key">One of the numeric keys of BUSINESS-MODEL.md §2.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <exception cref="InvalidOperationException">The tenant has no plan, or its plan lacks the key: never "unlimited".</exception>
    Task<int> GetAsync(string key, CancellationToken ct);
}
