using System.Text;
using Microsoft.Extensions.Options;
using Orak.Modules.Media.Storage;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Tenancy;

namespace Orak.UnitTests;

[Trait("Feature", "F-MED-01")]
public sealed class LocalDiskFileStorageTests : IDisposable
{
    private static readonly Guid TenantA = Guid.Parse("0193b7c0-0000-7000-8000-00000000000a");
    private static readonly Guid TenantB = Guid.Parse("0193b7c0-0000-7000-8000-00000000000b");
    private static readonly Guid AssetId = Guid.Parse("0193b7c0-0000-7000-8000-0000000000ff");
    private static readonly string SomePath =
        StoragePath.For(new DateTimeOffset(2027, 1, 1, 1, 0, 0, TimeSpan.FromHours(3.5)), AssetId, "thumb", "webp");

    private readonly string _root = Directory.CreateTempSubdirectory("orak-storage-").FullName;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void For_UsesUtcMonthAndIdsOnly() => SomePath.ShouldBe("2026/12/0193b7c00000700080000000000000ff/thumb.webp");

    [Theory]
    [InlineData("../thumb", "webp")]
    [InlineData("a/b", "webp")]
    [InlineData("Thumb", "webp")]
    [InlineData("", "webp")]
    [InlineData("thumb", "")]
    [InlineData("thumb", "webp/..")]
    public void For_NameThatIsNotPlain_Throws(string variant, string extension) =>
        Should.Throw<ArgumentException>(() => StoragePath.For(DateTimeOffset.UnixEpoch, AssetId, variant, extension));

    [Fact]
    public async Task Save_NewFile_IsReadBackFromTheTenantFolder()
    {
        var storage = For(TenantA);

        await storage.SaveAsync(SomePath, Content("one"), Ct);

        (await ReadAsync(storage)).ShouldBe("one");
        storage.Exists(SomePath).ShouldBeTrue();
        Files().ShouldBe([$"{TenantA:D}/{SomePath}"]);
    }

    [Fact]
    public async Task Save_ExistingFile_ReplacesIt()
    {
        var storage = For(TenantA);
        await storage.SaveAsync(SomePath, Content("a longer first version"), Ct);

        await storage.SaveAsync(SomePath, Content("two"), Ct);

        (await ReadAsync(storage)).ShouldBe("two");
        Files().Length.ShouldBe(1);
    }

    [Fact]
    public async Task Save_SourceFailsHalfway_LeavesThePreviousFileAndNoRemains()
    {
        var storage = For(TenantA);
        await storage.SaveAsync(SomePath, Content("one"), Ct);

        await Should.ThrowAsync<IOException>(() => storage.SaveAsync(SomePath, new BreakingStream(), Ct));

        (await ReadAsync(storage)).ShouldBe("one");
        Files().Length.ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task DeleteFolderOf_RemovesTheWholeAssetAndNothingElse()
    {
        var (storage, other) = (For(TenantA), For(TenantB));
        var neighbour = StoragePath.For(new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), Guid.CreateVersion7(), "thumb", "webp");
        await storage.SaveAsync(SomePath, Content("one"), Ct);
        await storage.SaveAsync(SomePath.Replace("thumb", "md", StringComparison.Ordinal), Content("two"), Ct);
        await storage.SaveAsync(neighbour, Content("three"), Ct);
        await other.SaveAsync(SomePath, Content("four"), Ct);

        storage.DeleteFolderOf(SomePath);
        storage.DeleteFolderOf(SomePath);

        Files().Order().ShouldBe(new[] { $"{TenantA:D}/{neighbour}", $"{TenantB:D}/{SomePath}" }.Order());
        Should.Throw<ArgumentException>(() => storage.DeleteFolderOf("2026/12"));
    }

    [Fact]
    public async Task Delete_ExistingFile_IsGoneAndASecondDeleteFindsNothing()
    {
        var storage = For(TenantA);
        await storage.SaveAsync(SomePath, Content("one"), Ct);

        storage.Delete(SomePath).ShouldBeTrue();

        storage.Exists(SomePath).ShouldBeFalse();
        storage.OpenRead(SomePath).ShouldBeNull();
        storage.Delete(SomePath).ShouldBeFalse();
    }

    [Fact]
    public async Task OtherTenant_SamePath_FindsNothingAndDeletesNothing()
    {
        await For(TenantA).SaveAsync(SomePath, Content("one"), Ct);
        var other = For(TenantB);

        other.Exists(SomePath).ShouldBeFalse();
        other.OpenRead(SomePath).ShouldBeNull();
        other.Delete(SomePath).ShouldBeFalse();

        For(TenantA).Exists(SomePath).ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("thumb.webp")]
    [InlineData("../0193b7c0-0000-7000-8000-00000000000b/2026/12/0193b7c0000070008000000000000fff/thumb.webp")]
    [InlineData("2026/12/../../../secret.txt")]
    [InlineData("2026/12/0193b7c00000700080000000000000ff/../thumb.webp")]
    [InlineData("2026\\12\\0193b7c00000700080000000000000ff\\thumb.webp")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("2026/12/0193b7c00000700080000000000000ff/thumb.webp:hidden")]
    [InlineData("2026/12/0193b7c00000700080000000000000ff/thumb.webp\n")]
    [InlineData("2026/12/0193b7c00000700080000000000000ff/thumb.webp\0.txt")]
    [InlineData("2026/12/0193b7c00000700080000000000000ff/%2e%2e.webp")]
    public async Task AnyMember_PathNotBuiltByTheServer_Throws(string path)
    {
        var storage = For(TenantA);

        await Should.ThrowAsync<ArgumentException>(() => storage.SaveAsync(path, Content("x"), Ct));
        Should.Throw<ArgumentException>(() => storage.OpenRead(path));
        Should.Throw<ArgumentException>(() => storage.Exists(path));
        Should.Throw<ArgumentException>(() => storage.Delete(path));

        Files().ShouldBeEmpty();
    }

    [Fact]
    public async Task AnyMember_WithoutTenant_Throws()
    {
        var storage = For(null);

        await Should.ThrowAsync<TenantIsolationException>(() => storage.SaveAsync(SomePath, Content("x"), Ct));
        Should.Throw<TenantIsolationException>(() => storage.OpenRead(SomePath));
        Should.Throw<TenantIsolationException>(() => storage.Exists(SomePath));
        Should.Throw<TenantIsolationException>(() => storage.Delete(SomePath));
    }

    private static MemoryStream Content(string text) => new(Encoding.UTF8.GetBytes(text));

    private static async Task<string> ReadAsync(LocalDiskFileStorage storage)
    {
        await using var stream = storage.OpenRead(SomePath).ShouldNotBeNull();
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(Ct);
    }

    private LocalDiskFileStorage For(Guid? tenantId)
    {
        var context = new TenantContext();
        if (tenantId is { } id)
        {
            context.BeginScope(id);
        }

        return new LocalDiskFileStorage(context, Options.Create(new StorageOptions { Root = _root }));
    }

    private string[] Files() =>
        [.. Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_root, f).Replace('\\', '/'))];

    private sealed class BreakingStream : MemoryStream
    {
        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            await destination.WriteAsync(new byte[] { 1, 2, 3 }, cancellationToken);
            throw new IOException("The connection was lost.");
        }
    }
}
