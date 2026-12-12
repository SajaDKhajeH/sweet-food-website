namespace Orak.SharedKernel.Tenancy;

/// <summary>A tenant boundary would have been crossed. Never catch and swallow this.</summary>
public sealed class TenantIsolationException(string message) : Exception(message);
