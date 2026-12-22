using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Media.Storage;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-MED-01")]
public sealed class FileStorageTests
{
    // Neither app needs its database to store or read a file.
    private const string NoDatabase = "Server=127.0.0.1,1;Database=None;User Id=x;Password=x;Encrypt=False;Connect Timeout=1";

    [Fact]
    public async Task FileSavedByTheCms_IsReadByThePublicAppForThatTenantOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var root = Directory.CreateTempSubdirectory("orak-shared-").FullName;
        await using var cms = WebHosts.Host<Orak.Web.Cms.CmsHost>(NoDatabase, configure: b => b.UseSetting("Storage:Root", root));
        await using var site = WebHosts.Host<Orak.Web.Public.PublicHost>(NoDatabase, configure: b => b.UseSetting("Storage:Root", root));
        var (owner, other) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var path = StoragePath.For(DateTimeOffset.UnixEpoch, Guid.CreateVersion7(), "original", "png");

        await using (var scope = cms.Services.CreateAsyncScope())
        using (scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(owner))
        {
            await scope.ServiceProvider.GetRequiredService<IFileStorage>()
                .SaveAsync(path, new MemoryStream(Encoding.UTF8.GetBytes("picture")), ct);
        }

        (await ReadFromPublicAsync(owner)).ShouldBe("picture");
        (await ReadFromPublicAsync(other)).ShouldBeNull();

        async Task<string?> ReadFromPublicAsync(Guid tenantId)
        {
            await using var scope = site.Services.CreateAsyncScope();
            using var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(tenantId);
            await using var file = scope.ServiceProvider.GetRequiredService<IFileStorage>().OpenRead(path);
            return file is null ? null : await new StreamReader(file).ReadToEndAsync(ct);
        }
    }

    [Fact]
    public async Task RelativeRoot_CountsFromTheAppFolder()
    {
        await using var site = WebHosts.Host<Orak.Web.Public.PublicHost>(
            NoDatabase, configure: b => b.UseSetting("Storage:Root", "../media-of-a-test"));

        var content = site.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        site.Services.GetRequiredService<IOptions<StorageOptions>>().Value.Root
            .ShouldBe(Path.GetFullPath("../media-of-a-test", content));
    }
}
