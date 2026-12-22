using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Media.Storage;

/// <summary>Files under <c>{Storage:Root}/{TenantId}/</c>. The Public app only ever reads them.</summary>
internal sealed class LocalDiskFileStorage(ITenantContext tenantContext, IOptions<StorageOptions> options) : IFileStorage
{
    public async Task SaveAsync(string path, Stream content, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var target = Resolve(path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        // The other app may read the target at any moment, so it appears complete or not at all.
        var partial = $"{target}.{Guid.NewGuid():N}.partial";
        try
        {
            await using (var file = new FileStream(
                partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
            {
                await content.CopyToAsync(file, ct);
            }

            File.Move(partial, target, overwrite: true);
        }
        catch
        {
            File.Delete(partial);
            throw;
        }
    }

    public Stream? OpenRead(string path)
    {
        try
        {
            return new FileStream(
                Resolve(path), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public bool Exists(string path) => File.Exists(Resolve(path));

    public bool Delete(string path)
    {
        var target = Resolve(path);
        if (!File.Exists(target))
        {
            return false;
        }

        File.Delete(target);
        return true;
    }

    public void DeleteFolderOf(string path)
    {
        // The path has the shape {yyyy}/{MM}/{assetId}/{file}, so this is the folder of one asset and nothing above it.
        var folder = Path.GetDirectoryName(Resolve(path))!;
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private string Resolve(string path)
    {
        var tenantId = tenantContext.TenantId
            ?? throw new TenantIsolationException("Files cannot be reached without a tenant.");
        if (!StoragePath.IsValid(path))
        {
            throw new ArgumentException("Not a storage path.", nameof(path));
        }

        return Path.Combine([options.Value.Root, tenantId.ToString("D"), .. path.Split('/')]);
    }
}
