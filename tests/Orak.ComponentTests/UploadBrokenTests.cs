using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MudBlazor;
using Orak.Modules.Studio.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Cms.Components.Pages.Studio;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.ComponentTests;

/// <summary>An upload whose connection breaks costs the user that upload, and not the page with everything typed there.</summary>
public sealed class UploadBrokenTests : IAsyncDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("orak-upload-").FullName;
    private readonly MediaTestContext _context;

    public UploadBrokenTests()
    {
        _context = new((services, context) => services.AddScoped(_ =>
        {
            var studio = Options.Create(new StudioOptions { MinFreeDiskGigabytes = 0 });
            return new FilmService(
                new OrakDbContext(
                    new DbContextOptionsBuilder<OrakDbContext>().UseSqlServer("Server=none").Options, context.Tenants, new OrakModelOptions([])),
                new Everything(),
                null!,
                new FilmStore(
                    context.Tenants, Options.Create(new StorageOptions { Root = _folder }), studio, context.Clock, NullLogger<FilmStore>.Instance),
                studio);
        }));
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    [Trait("Feature", "F-STU-03")]
    public async Task Film_SaysSo_AndCanBeSentAgain()
    {
        using var tenant = _context.Tenants.BeginScope(Guid.CreateVersion7());
        var waits = new List<bool>();
        var upload = _context.Render<FilmUpload>(p => p
            .Add(u => u.Field, "File").Add(u => u.Label, "Film").Add(u => u.UploadingChanged, waits.Add));

        await Send<IBrowserFile>(upload, new BrokenFile());

        upload.Find("[role=alert]").TextContent.ShouldBe(Text("Cms.Film.UploadBroken"));
        waits.ShouldBe([true, false]);
        Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Feature", "F-MED-01")]
    public async Task Image_SaysSo_AndCanBeSentAgain()
    {
        var waits = new List<bool>();
        var upload = _context.Render<ImageUpload>(p => p
            .Add(u => u.Field, "Image").Add(u => u.Label, "Image").Add(u => u.UploadingChanged, waits.Add));

        await Send<IBrowserFile>(upload, new BrokenFile());

        upload.Find("[role=alert]").TextContent.ShouldBe(Text("Cms.Media.UploadBroken"));
        waits.ShouldBe([true, false]);
    }

    [Fact]
    [Trait("Feature", "F-MED-01")]
    public async Task Images_SaySo_AndCanBeSentAgain()
    {
        var waits = new List<bool>();
        var gallery = _context.Render<ImageGallery>(p => p
            .Add(u => u.Field, "Images").Add(u => u.Label, "Images").Add(u => u.Images, []).Add(u => u.MaxCount, 5).Add(u => u.UploadingChanged, waits.Add));

        await Send<IReadOnlyList<IBrowserFile>>(gallery, [new BrokenFile()]);

        gallery.Find("[role=alert]").TextContent.ShouldBe(Text("Cms.Media.UploadBroken"));
        waits.ShouldBe([true, false]);
    }

    private static Task Send<T>(IRenderedComponent<IComponent> page, T files) =>
        page.InvokeAsync(() => page.FindComponent<MudFileUpload<T>>().Instance.FilesChanged.InvokeAsync(files));

    private string Text(string key) => _context.Services.GetRequiredService<IStringLocalizer<SharedResource>>()[key];

    private sealed class BrokenFile : IBrowserFile
    {
        public string Name => "a";

        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;

        public long Size => 1000;

        public string ContentType => "video/mp4";

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) => new BrokenStream();
    }

    private sealed class BrokenStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("The connection broke.");

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) =>
            throw new IOException("The connection broke.");
    }

    private sealed class Everything : IPermissionGuard
    {
        public Result Require(Permission permission) => Result.Success();

        public bool IsAllowed(Permission permission) => true;
    }
}
