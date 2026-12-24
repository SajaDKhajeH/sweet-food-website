using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Domain;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

public sealed class MediaLibraryTests(PlatformEntitiesTests.Database database, SqlServerFixture sql)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private readonly Guid _tenant = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private TenancyHost Host => database.Host;

    public ValueTask InitializeAsync()
    {
        (Host.User.Role, Host.User.UserId) = (Roles.TenantOwner, Guid.CreateVersion7());
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        (Host.User.Role, Host.User.UserId) = (null, null);
        return ValueTask.CompletedTask;
    }

    private async Task<T> Run<TService, T>(Func<TService, Task<T>> action, Guid? tenant = null)
        where TService : notnull
    {
        await using var session = Host.Open(tenant ?? _tenant);
        return await action(session.Services.GetRequiredService<TService>());
    }

    private Task<T> Library<T>(Func<IMediaLibrary, Task<T>> action, Guid? tenant = null) => Run(action, tenant);

    private Task<T> Query<T>(Func<OrakDbContext, Task<T>> action, Guid? tenant = null) => Run(action, tenant);

    private async Task<Guid> AddImage(string name = "a.png", Guid? tenant = null)
    {
        // In the order of time, as the library sorts them.
        Host.Clock.Advance(TimeSpan.FromSeconds(1));
        return (await Run<IMediaService, Result<Guid>>(
            s => s.UploadAsync(name, new MemoryStream(TestImages.Png(10, 10)), Ct), tenant)).Value;
    }

    private async Task<Guid> AddCategory(Guid? image = null, string? html = null)
    {
        var result = await Run<ShopCategoryService, Result<Guid>>(s => s.SaveAsync(
            null, new ShopCategoryInput { Name = $"C {Guid.NewGuid():N}", ImageMediaId = image, DescriptionHtml = html }, Ct));
        result.Error.ShouldBeNull();
        return result.Value;
    }

    private static string Html(Guid image) => $"<p>Text</p><img src=\"/media/{image:N}/md\" alt=\"Red\" width=\"10\" height=\"10\">";

    private async Task<IReadOnlyList<MediaUse>> Uses(Guid image) => (await Library(l => l.GetUsesAsync(image, Ct))).Value;

    private async Task<Error?> Delete(Guid image, Guid? tenant = null) => (await Library(l => l.DeleteAsync(image, Ct), tenant)).Error;

    private string FolderOf(Guid tenant, Guid image) =>
        Path.Combine(Host.StorageRoot, tenant.ToString("D"), Host.Clock.GetUtcNow().ToString("yyyy'/'MM"), image.ToString("N"));

    [Fact]
    [Trait("Feature", "F-MED-03")]
    public async Task List_NewestFirstInPages_OfTheTenantOnly()
    {
        var images = new List<Guid>();
        for (var i = 0; i < 26; i++)
        {
            images.Add(await AddImage($"photo-{i}.png"));
        }

        images.Reverse();
        await AddImage(tenant: Guid.CreateVersion7());

        var first = (await Library(l => l.ListAsync(null, 1, Ct))).Value;
        var second = (await Library(l => l.ListAsync(null, 2, Ct))).Value;
        var beyond = (await Library(l => l.ListAsync(null, 3, Ct))).Value;

        first.TotalCount.ShouldBe(26);
        first.Items.Select(i => i.Id).ShouldBe(images.Take(25));
        second.Items.Select(i => i.Id).ShouldBe(images.Skip(25));
        (beyond.Items.Count, beyond.TotalCount).ShouldBe((0, 26));
        first.Items[0].ShouldSatisfyAllConditions(
            i => i.FileName.ShouldBe("photo-25.png"),
            i => (i.Width, i.Height, i.AltText, i.IsUsed).ShouldBe((10, 10, "", false)),
            i => i.SizeBytes.ShouldBeGreaterThan(0));

        var storage = (await Library(l => l.GetStorageUseAsync(Ct))).Value;
        storage.Count.ShouldBe(26);
        storage.SizeBytes.ShouldBe(first.Items.Concat(second.Items).Sum(i => i.SizeBytes));
        (await Library(l => l.GetStorageUseAsync(Ct), Guid.CreateVersion7())).Value.ShouldBe(new MediaStorageUse(0, 0));
    }

    [Fact]
    [Trait("Feature", "F-MED-03")]
    public async Task List_Search_FindsNameAndDescriptionWhateverTheKeyboard()
    {
        // The Arabic yeh and kaf, as an old phone writes them into a file name.
        var arabic = await AddImage("\u0643\u062A\u0627\u0646 \u0622\u0628\u064A.png");
        var described = await AddImage("IMG_1.png");
        var percent = await AddImage("100%.png");
        (await Library(l => l.DescribeAsync(described, " \u0643\u062A\u0627\u0646 ", Ct))).Value.ShouldBe("\u06A9\u062A\u0627\u0646");

        async Task<IEnumerable<Guid>> Search(string text) =>
            (await Library(l => l.ListAsync(text, 1, Ct))).Value.Items.Select(i => i.Id);

        (await Search("\u0643\u062A\u0627\u0646")).ShouldBe([described, arabic]);
        (await Search("\u06A9\u062A\u0627\u0646")).ShouldContain(described);
        (await Search("img_")).ShouldBe([described]);
        (await Search("%")).ShouldBe([percent]);
        (await Search("linen")).ShouldBeEmpty();
        (await Library(l => l.ListAsync(null, 1, Ct, onlyUndescribed: true))).Value.Items.Select(i => i.Id).ShouldBe([percent, arabic]);
    }

    [Fact]
    [Trait("Feature", "F-MED-03")]
    public async Task Describe_IsStoredAndShownOnTheSite_AndRefusedWhenTooLongOrForeign()
    {
        var image = await AddImage();

        (await Library(l => l.DescribeAsync(image, "Red linen", Ct))).IsSuccess.ShouldBeTrue();

        (await Run<IMediaReader, string>(async r => (await r.FindAsync([image], Ct))[image].AltText)).ShouldBe("Red linen");
        (await Library(l => l.DescribeAsync(image, new string('a', 301), Ct))).Error.ShouldBe(MediaErrors.AltTextTooLong);
        (await Library(l => l.DescribeAsync(image, "x", Ct), Guid.CreateVersion7())).Error.ShouldBe(MediaErrors.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-MED-03")]
    public async Task Delete_Unused_HidesItEverywhereAndIsAudited()
    {
        var image = await AddImage();

        (await Delete(image)).ShouldBeNull();

        (await Library(l => l.ListAsync(null, 1, Ct))).Value.TotalCount.ShouldBe(0);
        (await Run<IMediaReader, int>(async r => (await r.FindAsync([image], Ct)).Count)).ShouldBe(0);
        (await Run<IMediaReader, MediaFile?>(r => r.OpenAsync(image, "thumb", true, Ct))).ShouldBeNull();
        (await Delete(image)).ShouldBe(MediaErrors.NotFound);
        Directory.Exists(FolderOf(_tenant, image)).ShouldBeTrue();
        (await Query(db => db.Set<AuditLog>().CountAsync(a => a.Action == "MediaAsset.Deleted" && a.EntityId == image, Ct)))
            .ShouldBe(1);
    }

    [Theory]
    [Trait("Feature", "F-MED-03")]
    [InlineData(Roles.SuperAdmin)]
    [InlineData(null)]
    public async Task EveryMethod_NotStaffOfTheTenant_IsForbidden(string? role)
    {
        var image = await AddImage();
        Host.User.Role = role;

        (await Library(l => l.ListAsync(null, 1, Ct))).IsSuccess.ShouldBeFalse();
        (await Library(l => l.GetStorageUseAsync(Ct))).IsSuccess.ShouldBeFalse();
        (await Library(l => l.GetUsesAsync(image, Ct))).IsSuccess.ShouldBeFalse();
        (await Library(l => l.DescribeAsync(image, "x", Ct))).IsSuccess.ShouldBeFalse();
        (await Library(l => l.DeleteAsync(image, Ct))).IsSuccess.ShouldBeFalse();

        Host.User.Role = Roles.TenantEditor;
        (await Library(l => l.ListAsync(null, 1, Ct))).Value.Items.ShouldHaveSingleItem().AltText.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task Delete_OfAnotherTenant_IsNotFound()
    {
        var image = await AddImage();

        (await Delete(image, Guid.CreateVersion7())).ShouldBe(MediaErrors.NotFound);

        (await Library(l => l.ListAsync(null, 1, Ct))).Value.TotalCount.ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task Category_UsesItsImageAndThoseOfItsText_UntilTheyAreRemoved()
    {
        var (image, inText) = (await AddImage(), await AddImage());
        var category = await AddCategory(image, Html(inText));

        (await Delete(image)).ShouldBe(MediaErrors.InUse);
        (await Delete(inText)).ShouldBe(MediaErrors.InUse);
        var use = (await Uses(inText)).ShouldHaveSingleItem();
        (use.OwnerType, use.OwnerId).ShouldBe(("ShopCategory", category));
        use.Name.ShouldNotBeNull().ShouldStartWith("C ");
        (await Library(l => l.ListAsync(null, 1, Ct))).Value.Items.ShouldAllBe(i => i.IsUsed);

        await Run<ShopCategoryService, Result<Guid>>(s => s.SaveAsync(category, new ShopCategoryInput { Name = "C", ImageMediaId = image }, Ct));
        (await Delete(inText)).ShouldBeNull();
        (await Delete(image)).ShouldBe(MediaErrors.InUse);

        (await Run<ShopCategoryService, Result>(s => s.DeleteAsync(category, Ct))).IsSuccess.ShouldBeTrue();
        (await Delete(image)).ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task Product_UsesGalleryColoursAndText_AndLetsGoWhenDeleted()
    {
        var (cover, colour, inText) = (await AddImage(), await AddImage(), await AddImage());
        var category = await AddCategory();
        var saved = await Run<ShopProductService, Result<Guid>>(s => s.SaveAsync(
            null,
            new ShopProductInput
            {
                Name = "Velvet",
                CategoryId = category,
                PriceToman = "1000",
                ImageIds = [cover],
                DescriptionHtml = Html(inText),
                // The same image twice is one usage.
                Variants = [new() { ColorName = "Red", Stock = "1", ImageMediaId = colour }, new() { ColorName = "Blue", Stock = "1", ImageMediaId = cover }],
            },
            Ct));
        saved.Error.ShouldBeNull();

        foreach (var image in new[] { cover, colour, inText })
        {
            (await Delete(image)).ShouldBe(MediaErrors.InUse);
            (await Uses(image)).ShouldBe([new MediaUse("ShopProduct", saved.Value, "Velvet")]);
        }

        (await Run<ShopProductService, Result>(s => s.DeleteAsync(saved.Value, Ct))).IsSuccess.ShouldBeTrue();
        (await Query(db => db.Set<MediaUsage>().AnyAsync(Ct))).ShouldBeFalse();
        (await Delete(cover)).ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task SettingsAndPages_UseTheirImages()
    {
        var (logo, icon, hero, inText) = (await AddImage(), await AddImage(), await AddImage(), await AddImage());
        (await Run<SiteSettingsService, Result<SiteSettingsInput>>(
            s => s.SaveAsync(
                new SiteSettingsInput
                {
                    BusinessName = "Shop",
                    LogoMediaId = logo,
                    SocialLinks = { [SocialNetwork.Eitaa] = "shop" },
                    SocialIcons = { [SocialNetwork.Eitaa] = icon },
                },
                Ct))).Error.ShouldBeNull();
        (await Run<ShopSettingsService, Result<ShopSettingsInput>>(
            s => s.SaveAsync(new ShopSettingsInput { HeroMediaId = hero }, Ct))).Error.ShouldBeNull();
        var page = await Run<StorePageService, Result<Guid>>(
            s => s.SaveAsync(null, new StorePageInput { Title = "About", BodyHtml = Html(inText) }, Ct));
        page.Error.ShouldBeNull();

        (await Uses(logo)).ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            u => u.OwnerType.ShouldBe(nameof(SiteSettings)), u => u.Name.ShouldBeNull());
        (await Uses(icon)).ShouldHaveSingleItem().OwnerType.ShouldBe(nameof(SiteSettings));
        (await Uses(hero)).ShouldHaveSingleItem().OwnerType.ShouldBe(nameof(ShopSettings));
        (await Uses(inText)).ShouldBe([new MediaUse(nameof(StorePage), page.Value, "About")]);
        foreach (var image in new[] { logo, icon, hero, inText })
        {
            (await Delete(image)).ShouldBe(MediaErrors.InUse);
        }

        (await Run<StorePageService, Result>(s => s.DeleteAsync(page.Value, Ct))).IsSuccess.ShouldBeTrue();
        (await Delete(inText)).ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task Save_TextWithADeletedOrForeignImage_IsRefused()
    {
        var deleted = await AddImage();
        (await Delete(deleted)).ShouldBeNull();
        var foreign = await AddImage(tenant: Guid.CreateVersion7());

        foreach (var image in new[] { deleted, foreign })
        {
            var result = await Run<StorePageService, Result<Guid>>(
                s => s.SaveAsync(null, new StorePageInput { Title = "About", BodyHtml = Html(image) }, Ct));
            result.Error!.Code.ShouldBe(ShopErrors.ImageNotFound.Code);
            result.Error.Details![StorePageService.ErrorField].ShouldBe(nameof(StorePageInput.BodyHtml));
        }

        (await Query(db => db.Set<StorePage>().AnyAsync(Ct))).ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task Delete_WhileSomebodyIsAboutToUseIt_WaitsAndIsRefused()
    {
        var image = await AddImage();
        await using var session = Host.Open(_tenant);
        await using var transaction = await session.Db.Database.BeginTransactionAsync(Ct);
        (await session.Services.GetRequiredService<IMediaUsageWriter>().SetAsync("ShopProduct", Guid.CreateVersion7(), [image], Ct))
            .ShouldBeTrue();
        await session.Db.SaveChangesAsync(Ct);

        var deletion = Delete(image);
        (await Task.WhenAny(deletion, Task.Delay(TimeSpan.FromSeconds(1), Ct))).ShouldNotBe(deletion);
        await transaction.CommitAsync(Ct);

        (await deletion).ShouldBe(MediaErrors.InUse);
        (await Library(l => l.ListAsync(null, 1, Ct))).Value.TotalCount.ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task Usage_OutsideATransaction_IsAnError() =>
        await Should.ThrowAsync<InvalidOperationException>(
            () => Run<IMediaUsageWriter, bool>(w => w.SetAsync("ShopProduct", Guid.CreateVersion7(), [], Ct)));

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task Cleanup_RemovesOnlyWhatWasDeletedThirtyDaysAgo()
    {
        var tenant = await CreateTenant();
        var (deleted, kept, later) = (await AddImage(tenant: tenant), await AddImage(tenant: tenant), await AddImage(tenant: tenant));
        var folders = new[] { deleted, kept, later }.ToDictionary(id => id, id => FolderOf(tenant, id));
        var interrupted = Guid.CreateVersion7();
        await Query(
            async db =>
            {
                db.Add(MediaAsset.Start(interrupted, "b.png", MediaFormat.Png, 1, 1, "00", $"2026/12/{interrupted:N}/original.png"));
                return await db.SaveChangesAsync(Ct);
            },
            tenant);
        (await Delete(deleted, tenant)).ShouldBeNull();

        Host.Clock.Advance(TimeSpan.FromDays(20));
        (await Delete(later, tenant)).ShouldBeNull();
        await Run<MediaCleanup, bool>(async c => { await c.RunAsync(Ct); return true; });
        Directory.Exists(folders[deleted]).ShouldBeTrue();

        Host.Clock.Advance(TimeSpan.FromDays(11));
        await Run<MediaCleanup, bool>(async c => { await c.RunAsync(Ct); return true; });

        Directory.Exists(folders[deleted]).ShouldBeFalse();
        Directory.Exists(folders[kept]).ShouldBeTrue();
        Directory.Exists(folders[later]).ShouldBeTrue();
        (await Query(db => db.Set<MediaAsset>().Select(a => a.Id).ToListAsync(Ct), tenant)).ShouldBe([kept, later], ignoreOrder: true);
        (await Query(db => db.Set<MediaVariant>().AnyAsync(v => v.MediaAssetId == deleted, Ct), tenant)).ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-MED-06")]
    public async Task Migration_RecordsTheImagesThatAreInUseAlready()
    {
        await using var old = new TenancyHost(sql.ConnectionString(SqlServerFixture.UniqueName("usage")), includeSamples: false);
        old.User.Role = Roles.TenantOwner;
        old.User.UserId = Guid.CreateVersion7();
        await using var session = old.Open(_tenant);
        var db = session.Db;
        await db.Database.MigrateAsync(Ct);

        var images = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            images.Add((await session.Services.GetRequiredService<IMediaService>()
                .UploadAsync("a.png", new MemoryStream(TestImages.Png(10, 10)), Ct)).Value);
        }

        db.ChangeTracker.Clear();
        T Make<T>(string property, Guid value)
            where T : class
        {
            var entity = (T)TenantEntityFactory.Add(db, db.Model.FindEntityType(typeof(T))!);
            db.Entry(entity).Property(property).CurrentValue = value;
            return entity;
        }

        var settings = Make<SiteSettings>("LogoMediaId", images[0]);
        var shop = Make<ShopSettings>("HeroMediaId", images[1]);
        var category = Make<ShopCategory>("ImageMediaId", images[2]);
        var picture = Make<ShopProductImage>("MediaAssetId", images[3]);
        var colour = Make<ShopProductVariant>("ImageMediaId", images[4]);
        // An id without an image, which nothing prevented so far.
        Make<ShopCategory>("ImageMediaId", Guid.CreateVersion7());
        await db.SaveChangesAsync(Ct);

        // Back to the schema before the table and forward again, because only the schema of today can be written to.
        await db.GetService<IMigrator>().MigrateAsync("20261222142708_Redirects", Ct);
        await db.Database.MigrateAsync(Ct);

        var usages = await db.Set<MediaUsage>().AsNoTracking().ToListAsync(Ct);
        usages.Select(u => (u.MediaAssetId, u.OwnerType, u.OwnerId, u.TenantId)).ShouldBe(
            [
                (images[0], nameof(SiteSettings), settings.Id, _tenant),
                (images[1], nameof(ShopSettings), shop.Id, _tenant),
                (images[2], nameof(ShopCategory), category.Id, _tenant),
                (images[3], nameof(ShopProduct), (Guid)db.Entry(picture).Property("ProductId").CurrentValue!, _tenant),
                (images[4], nameof(ShopProduct), (Guid)db.Entry(colour).Property("ProductId").CurrentValue!, _tenant),
            ],
            ignoreOrder: true);
    }

    private async Task<Guid> CreateTenant()
    {
        await using var session = Host.Open();
        using var platform = session.Services.GetRequiredService<IPlatformOperationScope>().Begin();
        var tenant = Tenant.Create("Sweet", $"t{Guid.NewGuid():N}", Vertical.FabricShop).Value;
        session.Db.Add(tenant);
        await session.Db.SaveChangesAsync(Ct);
        return tenant.Id;
    }
}
