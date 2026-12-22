namespace Orak.Modules.Media.Storage;

/// <summary>
/// The files of the current tenant (ADR-0009). Paths come from <see cref="StoragePath"/> and are relative
/// to the tenant's own folder, which the implementation takes from the tenant context: no caller names it.
/// Every member throws <see cref="SharedKernel.Tenancy.TenantIsolationException"/> without a tenant.
/// </summary>
internal interface IFileStorage
{
    /// <summary>Writes the whole file or nothing; a file already at the path is replaced.</summary>
    Task SaveAsync(string path, Stream content, CancellationToken ct = default);

    /// <summary>The file, for the caller to dispose; <c>null</c> when there is none.</summary>
    Stream? OpenRead(string path);

    bool Exists(string path);

    /// <summary>Whether there was a file to delete.</summary>
    bool Delete(string path);

    /// <summary>
    /// Deletes the folder of the asset that a file belongs to, with every size and whatever an interrupted upload left
    /// in it. Nothing happens when it is gone already.
    /// </summary>
    void DeleteFolderOf(string path);
}
