namespace Orak.SharedKernel.Tenancy;

/// <summary>
/// Marks a platform table that any caller may insert into and nobody may update or delete
/// (MULTITENANCY.md §3).
/// </summary>
public interface IAppendOnly : IPlatformOwned;
