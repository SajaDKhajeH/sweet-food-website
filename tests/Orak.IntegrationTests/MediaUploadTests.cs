using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Services;
using Orak.Modules.Media.Storage;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using SkiaSharp;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-MED-02")]
public sealed class MediaUploadTests(PlatformEntitiesTests.Database database)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private TenancyHost Host => database.Host;

    public ValueTask InitializeAsync()
    {
        // A user of its own for every test, because the rate limit outlives them.
        Host.User.UserId = Guid.CreateVersion7();
        Host.User.Role = Roles.TenantEditor;
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        (Host.User.UserId, Host.User.Role) = (null, null);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Upload_Photo_IsStoredInEverySizeForItsTenantOnly()
    {
        var (owner, other) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var photo = Photo();

        Guid id;
        await using (var session = Host.Open(owner))
        {
            var result = await UploadAsync(session, @"C:\fakepath\پارچه.jpg", photo);
            result.IsSuccess.ShouldBeTrue();
            id = result.Value;
        }

        await using (var session = Host.Open(owner))
        {
            var asset = await session.Db.Set<MediaAsset>().Include(a => a.Variants).SingleAsync(a => a.Id == id, Ct);
            asset.TenantId.ShouldBe(owner);
            asset.Status.ShouldBe(MediaStatus.Ready);
            (asset.OriginalFileName, asset.ContentType, asset.Width, asset.Height)
                .ShouldBe(("پارچه.jpg", "image/jpeg", 1000, 500));
            asset.Sha256.ShouldBe(Convert.ToHexStringLower(SHA256.HashData(photo)));
            asset.Variants.Count.ShouldBe(7);
            asset.SizeBytes.ShouldBe(asset.Variants.Sum(v => v.SizeBytes));
            asset.Variants.Single(v => v.Name == "original").StoragePath.ShouldBe(asset.StoragePath);

            var storage = session.Services.GetRequiredService<IFileStorage>();
            foreach (var variant in asset.Variants)
            {
                await using var file = storage.OpenRead(variant.StoragePath).ShouldNotBeNull();
                file.Length.ShouldBe(variant.SizeBytes);
            }
        }

        await using (var session = Host.Open(other))
        {
            (await session.Db.Set<MediaAsset>().AnyAsync(Ct)).ShouldBeFalse();
            (await session.Db.Set<MediaVariant>().AnyAsync(Ct)).ShouldBeFalse();
        }

        Directory.Exists(Path.Combine(Host.StorageRoot, owner.ToString("D"))).ShouldBeTrue();
        Directory.Exists(Path.Combine(Host.StorageRoot, other.ToString("D"))).ShouldBeFalse();
    }

    [Fact]
    public async Task Upload_RefusedFile_LeavesNothingBehind()
    {
        var tenant = Guid.CreateVersion7();
        await using var session = Host.Open(tenant);

        (await UploadAsync(session, "photo.jpg", "<script>alert(1)</script>"u8.ToArray())).Error
            .ShouldBe(MediaErrors.TypeNotAllowed);
        (await UploadAsync(session, "photo.jpg", new byte[(10 * 1024 * 1024) + 1])).Error
            .ShouldBe(MediaErrors.TooLarge);

        (await session.Db.Set<MediaAsset>().AnyAsync(Ct)).ShouldBeFalse();
        Directory.Exists(Path.Combine(Host.StorageRoot, tenant.ToString("D"))).ShouldBeFalse();
    }

    [Fact]
    public async Task Upload_FileOfExactlyTheGreatestSize_IsNotRefusedForItsSize()
    {
        await using var session = Host.Open(Guid.CreateVersion7());
        var upload = new byte[10 * 1024 * 1024];
        Photo().CopyTo(upload, 0);

        (await UploadAsync(session, "photo.jpg", upload)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Upload_StorageFails_NeverShowsTheAssetAsReady()
    {
        var tenant = Guid.CreateVersion7();
        await using var session = Host.Open(tenant);
        // A file where the folder of the tenant belongs.
        await File.WriteAllTextAsync(Path.Combine(Host.StorageRoot, tenant.ToString("D")), "", Ct);

        await Should.ThrowAsync<IOException>(() => UploadAsync(session, "photo.jpg", Photo()));

        var asset = await session.Db.Set<MediaAsset>().AsNoTracking().SingleAsync(Ct);
        asset.Status.ShouldBe(MediaStatus.Processing);
    }

    [Fact]
    public async Task Upload_MoreThanThirtyInAMinute_IsRefusedForThatUserOnly()
    {
        await using var session = Host.Open(Guid.CreateVersion7());
        for (var i = 0; i < 30; i++)
        {
            (await UploadAsync(session, "a.txt", [1])).Error.ShouldBe(MediaErrors.TypeNotAllowed);
        }

        (await UploadAsync(session, "photo.jpg", Photo())).Error.ShouldBe(MediaErrors.TooManyUploads);

        Host.User.UserId = Guid.CreateVersion7();
        (await UploadAsync(session, "photo.jpg", Photo())).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(Roles.SuperAdmin)]
    [InlineData(null)]
    public async Task Upload_NotStaffOfTheTenant_IsForbidden(string? role)
    {
        Host.User.Role = role;
        await using var session = Host.Open(Guid.CreateVersion7());

        (await UploadAsync(session, "photo.jpg", Photo())).IsSuccess.ShouldBeFalse();

        (await session.Db.Set<MediaAsset>().AnyAsync(Ct)).ShouldBeFalse();
    }

    private static Task<Result<Guid>> UploadAsync(TenantSession session, string name, byte[] content) =>
        session.Services.GetRequiredService<IMediaService>().UploadAsync(name, new MemoryStream(content), Ct);

    private static byte[] Photo()
    {
        using var bitmap = new SKBitmap(1000, 500);
        bitmap.Erase(SKColors.Teal);
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }
}
