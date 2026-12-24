using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-SHP-02")]
public sealed class ShopProductTests(PlatformEntitiesTests.Database database, SqlServerFixture sql)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private readonly Guid _tenant = Guid.CreateVersion7();
    private Guid _category;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (Roles.TenantOwner, Guid.CreateVersion7());
        _category = await AddCategory("Curtain");
    }

    public ValueTask DisposeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (null, null);
        return ValueTask.CompletedTask;
    }

    private async Task<T> Run<T>(Func<ShopProductService, Task<T>> action, Guid? tenant = null)
    {
        await using var session = database.Host.Open(tenant ?? _tenant);
        return await action(session.Services.GetRequiredService<ShopProductService>());
    }

    private async Task<Guid> AddCategory(string name, Guid? tenant = null)
    {
        await using var session = database.Host.Open(tenant ?? _tenant);
        return (await session.Services.GetRequiredService<ShopCategoryService>()
            .SaveAsync(null, new ShopCategoryInput { Name = name }, Ct)).Value;
    }

    private async Task<Guid> AddImage()
    {
        await using var session = database.Host.Open(_tenant);
        return (await session.Services.GetRequiredService<IMediaService>()
            .UploadAsync("a.png", new MemoryStream(TestImages.Png(10, 10)), Ct)).Value;
    }

    private ShopProductInput Input(string name = "Velvet", string stock = "10") => new()
    {
        Name = name,
        CategoryId = _category,
        PriceToman = "185000",
        Variants = [new() { Stock = stock }],
    };

    private Task<Result<Guid>> Save(ShopProductInput input, Guid? id = null, Guid? tenant = null) =>
        Run(s => s.SaveAsync(id, input, Ct), tenant);

    private async Task<Guid> Add(ShopProductInput input)
    {
        var result = await Save(input);
        result.Error.ShouldBeNull();
        return result.Value;
    }

    private async Task<ShopProductInput> Get(Guid id) => (await Run(s => s.GetAsync(id, Ct))).Value;

    private async Task<T> Query<T>(Func<OrakDbContext, Task<T>> query)
    {
        await using var session = database.Host.Open(_tenant);
        return await query(session.Db);
    }

    /// <summary>As the checkout will do it: on the stored value.</summary>
    private Task<int> Sell(Guid variant, decimal quantity) =>
        Query(db => db.Set<ShopProductVariant>()
            .Where(v => v.Id == variant && v.StockQuantity >= quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity - quantity), Ct));

    [Fact]
    public async Task Save_NewProduct_EveryFieldIsReadBack()
    {
        var (cover, second, colour) = (await AddImage(), await AddImage(), await AddImage());

        var id = await Add(new ShopProductInput
        {
            Name = " Velvet  Royal ",
            CategoryId = _category,
            ShortDescription = "Soft",
            DescriptionHtml = "<p onclick=\"x()\">Soft</p><script>alert(1)</script>",
            PriceToman = "۱۸۵٬۰۰۰",
            MinQuantity = "۱٫۵",
            QuantityStep = "٠٫٢٥",
            WidthCm = "۲۸۰",
            Composition = "Polyester",
            UsageText = "Curtains",
            CareText = "Cold wash",
            IsFeatured = true,
            Status = PublishStatus.Published,
            SortOrder = "۳",
            SeoTitle = "Buy velvet",
            SeoDescription = "Velvet by the metre",
            ImageIds = [cover, second, cover],
            Variants =
            [
                new() { ColorName = "Red", ColorHex = "#FF0000", Stock = "۱۲٫۵", ImageMediaId = colour },
                new() { ColorName = "Blue", Stock = "0", IsActive = false },
            ],
        });

        var stored = await Get(id);
        stored.Slug.ShouldBe("velvet-royal");
        stored.CategoryId.ShouldBe(_category);
        stored.ShortDescription.ShouldBe("Soft");
        stored.DescriptionHtml.ShouldBe("<p>Soft</p>");
        stored.SaleUnit.ShouldBe(SaleUnit.Metre);
        stored.PriceToman.ShouldBe("۱۸۵٬۰۰۰");
        (stored.MinQuantity, stored.QuantityStep, stored.WidthCm, stored.SortOrder).ShouldBe(("۱٫۵", "۰٫۲۵", "۲۸۰", "۳"));
        (stored.Composition, stored.UsageText, stored.CareText).ShouldBe(("Polyester", "Curtains", "Cold wash"));
        (stored.SeoTitle, stored.SeoDescription).ShouldBe(("Buy velvet", "Velvet by the metre"));
        (stored.IsFeatured, stored.Status).ShouldBe((true, PublishStatus.Published));
        stored.ImageIds.ShouldBe([cover, second]);
        stored.Variants.Select(v => (v.ColorName, v.ColorHex, v.Stock, v.StockSeen, v.ImageMediaId, v.IsActive)).ShouldBe(
        [
            ("Red", "#ff0000", "۱۲٫۵", 12.5m, colour, true),
            ("Blue", null, "۰", 0m, null, false),
        ]);

        // Typed in Toman, stored in Rial.
        (await Query(db => db.Set<ShopProduct>().Where(p => p.Id == id).Select(p => p.UnitPriceRial).SingleAsync(Ct)))
            .ShouldBe(1_850_000m);
        (await Query(db => db.Set<ShopProductImage>().Where(i => i.ProductId == id && i.IsCover)
            .Select(i => i.MediaAssetId).SingleAsync(Ct))).ShouldBe(cover);
    }

    [Fact]
    public async Task Save_WrongInput_NamesTheField()
    {
        var cases = new (Action<ShopProductInput> Change, string Code, string Field)[]
        {
            (i => i.Name = " ", "shop.catalog.name_required", "Name"),
            (i => i.Slug = "!!", "shop.catalog.slug_invalid", "Slug"),
            (i => i.CategoryId = null, "shop.product.category_required", "CategoryId"),
            (i => i.CategoryId = Guid.CreateVersion7(), "shop.category.not_found", "CategoryId"),
            (i => i.Status = 0, "shop.catalog.status_invalid", "Status"),
            (i => i.SaleUnit = 0, "shop.product.unit_invalid", "SaleUnit"),
            (i => i.ShortDescription = new string('a', 501), "shop.catalog.text_too_long", "ShortDescription"),
            (i => i.PriceToman = null, "shop.product.price_invalid", "PriceToman"),
            (i => i.PriceToman = "0", "shop.product.price_invalid", "PriceToman"),
            (i => i.PriceToman = "10.5", "shop.product.price_invalid", "PriceToman"),
            (i => i.PriceToman = "1000000001", "shop.product.price_invalid", "PriceToman"),
            (i => i.MinQuantity = "0", "shop.product.quantity_invalid", "MinQuantity"),
            (i => i.MinQuantity = "1.255", "shop.product.quantity_invalid", "MinQuantity"),
            (i => i.QuantityStep = "a", "shop.product.quantity_invalid", "QuantityStep"),
            (i => i.SaleUnit = SaleUnit.Piece, "shop.product.quantity_not_whole", "QuantityStep"),
            (i => i.WidthCm = "0", "shop.product.width_invalid", "WidthCm"),
            (i => i.SortOrder = "1.5", "shop.product.sort_order_invalid", "SortOrder"),
            (i => i.Variants = [], "shop.product.variant_required", "Variants"),
            (i => i.Variants = [.. Enumerable.Repeat(new ShopProductVariantInput(), 51)], "shop.product.too_many_variants", "Variants"),
            (i => i.Variants = [new() { ColorName = "Red" }, new()], "shop.product.color_name_required", "Variants-1-ColorName"),
            (i => i.Variants = [new() { ColorName = "Red" }, new() { ColorName = "red " }], "shop.product.color_name_repeated", "Variants-1-ColorName"),
            (i => i.Variants[0].ColorHex = "red", "shop.product.color_invalid", "Variants-0-ColorHex"),
            (i => i.Variants[0].Stock = "", "shop.product.stock_invalid", "Variants-0-Stock"),
            (i => i.Variants[0].Stock = "10000000", "shop.product.stock_invalid", "Variants-0-Stock"),
            (i => i.Variants[0].ImageMediaId = Guid.CreateVersion7(), "shop.catalog.image_not_found", "Variants-0-ImageMediaId"),
            (i => i.ImageIds = [Guid.CreateVersion7()], "shop.catalog.image_not_found", "ImageIds"),
            (i => i.ImageIds = [.. Enumerable.Range(0, 13).Select(_ => Guid.CreateVersion7())], "shop.product.too_many_images", "ImageIds"),
        };

        foreach (var (change, code, field) in cases)
        {
            var input = Input();
            change(input);
            var error = (await Save(input)).Error.ShouldNotBeNull();
            (error.Code, error.Details.ShouldNotBeNull()[ShopProductService.ErrorField]).ShouldBe((code, field));
        }

        (await Run(s => s.ListAsync(new(), 1, Ct))).Value.TotalCount.ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-CNT-17")]
    public async Task Save_SeveralWrongFields_NamesThemAll()
    {
        var input = Input();
        (input.Name, input.PriceToman) = (" ", "x");
        input.Variants = [new() { ColorName = "Red", Stock = "x" }, new() { Stock = "1", ColorHex = "red" }];

        var error = (await Save(input)).Error.ShouldNotBeNull();

        error.Others.Prepend(error).Select(e => e.Details![ShopProductService.ErrorField]).ShouldBe(
            ["Name", "PriceToman", "Variants-0-Stock", "Variants-1-ColorName", "Variants-1-ColorHex"], ignoreOrder: true);
    }

    [Fact]
    public async Task Save_ProductSoldByThePiece_TakesWholeNumbersOnly()
    {
        var input = Input(stock: "2.5");
        (input.SaleUnit, input.QuantityStep) = (SaleUnit.Piece, "1");
        (await Save(input)).Error.ShouldNotBeNull().Details.ShouldNotBeNull()[ShopProductService.ErrorField]
            .ShouldBe("Variants-0-Stock");

        input.Variants[0].Stock = "2";
        (await Save(input)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Save_StockAfterASale_AddsTheDifferenceInsteadOfOverwriting()
    {
        var id = await Add(Input(stock: "10"));
        var form = await Get(id);
        var variant = form.Variants[0].Id!.Value;
        (await Sell(variant, 2.5m)).ShouldBe(1);

        // Five metres have arrived; the user still sees ten.
        form.Variants[0].Stock = "15";
        (await Save(form, id)).IsSuccess.ShouldBeTrue();
        var after = await Get(id);
        after.Variants[0].StockSeen.ShouldBe(12.5m);

        // The stock was not touched, only the name.
        await Sell(variant, 0.5m);
        after.Name = "Velvet 2";
        (await Save(after, id)).IsSuccess.ShouldBeTrue();
        (await Get(id)).Variants[0].StockSeen.ShouldBe(12m);

        (await StockAudit(variant)).ShouldBe(["""{"name":"Velvet","from":"0","to":"10"}""", """{"name":"Velvet","from":"7.5","to":"12.5"}"""], ignoreOrder: true);
    }

    [Fact]
    public async Task Save_TakingMoreThanSalesHaveLeft_ChangesNothing()
    {
        var id = await Add(Input(stock: "10"));
        var form = await Get(id);
        var variant = form.Variants[0].Id!.Value;
        await Sell(variant, 8);

        (form.Variants[0].Stock, form.Name) = ("5", "Other name");
        var error = (await Save(form, id)).Error.ShouldNotBeNull();

        error.Code.ShouldBe("shop.product.stock_too_low");
        error.Details.ShouldNotBeNull()[ShopProductService.ErrorField].ShouldBe("Variants-0-Stock");
        var stored = await Get(id);
        (stored.Name, stored.Variants[0].StockSeen).ShouldBe(("Velvet", 2m));
        (await StockAudit(variant)).Length.ShouldBe(1);
    }

    [Fact]
    public async Task Save_SalesAtTheSameMoment_AreAllCounted()
    {
        var id = await Add(Input(stock: "100"));
        var form = await Get(id);
        var variant = form.Variants[0].Id!.Value;
        form.Variants[0].Stock = "150";

        var sales = Enumerable.Range(0, 20).Select(_ => Sell(variant, 1)).ToList();
        var saved = await Save(form, id);
        await Task.WhenAll(sales);

        saved.Error.ShouldBeNull();
        (await Get(id)).Variants[0].StockSeen.ShouldBe(130m);
    }

    [Fact]
    public async Task Save_OldForm_IsRefusedEvenWhenOnlyAColourChanged()
    {
        var id = await Add(Input());
        var (first, second) = (await Get(id), await Get(id));

        first.Variants[0].ColorName = "Red";
        (await Save(first, id)).IsSuccess.ShouldBeTrue();
        (await Save(second, id)).Error.ShouldNotBeNull().Code.ShouldBe("shop.product.conflict");

        (await Get(id)).Variants[0].ColorName.ShouldBe("Red");
    }

    [Fact]
    public async Task Save_ColoursAndImages_AreAddedReorderedAndRemoved()
    {
        var images = new[] { await AddImage(), await AddImage(), await AddImage() };
        var input = Input();
        input.ImageIds = [images[0], images[1]];
        input.Variants = [new() { ColorName = "Red", Stock = "1" }, new() { ColorName = "Blue", Stock = "2" }];
        var id = await Add(input);
        var form = await Get(id);
        var blue = form.Variants[1].Id;

        form.Variants = [form.Variants[1], new() { ColorName = "Green", Stock = "3" }];
        form.ImageIds = [images[1], images[2], images[0]];
        (await Save(form, id)).Error.ShouldBeNull();

        var stored = await Get(id);
        stored.Variants.Select(v => (v.ColorName, v.StockSeen)).ShouldBe([("Blue", 2m), ("Green", 3m)]);
        stored.Variants[0].Id.ShouldBe(blue);
        stored.ImageIds.ShouldBe([images[1], images[2], images[0]]);
        (await Query(db => db.Set<ShopProductImage>().CountAsync(i => i.ProductId == id, Ct))).ShouldBe(3);
    }

    [Fact]
    public async Task Save_ColourOfAnotherProduct_IsRefused()
    {
        var other = (await Get(await Add(Input("Other")))).Variants[0].Id;
        var id = await Add(Input());
        var form = await Get(id);

        form.Variants[0].Id = other;

        (await Save(form, id)).Error.ShouldNotBeNull().Code.ShouldBe("shop.product.conflict");
        (await Get(id)).Variants.ShouldHaveSingleItem().Id.ShouldNotBe(other);
    }

    [Fact]
    public async Task Save_SameSlugAtTheSameMoment_GivesOneProductAndNoCrash()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Save(Input("Silk"))));

        results.Count(r => r.IsSuccess).ShouldBe(1);
        results.Where(r => !r.IsSuccess).ShouldAllBe(r => r.Error!.Code == "shop.catalog.slug_taken");
    }

    [Fact]
    public async Task List_FiltersSearchesAndPages()
    {
        var other = await AddCategory("Sofa");
        for (var i = 1; i <= 26; i++)
        {
            await Add(Input($"Velvet {i}"));
        }

        var published = Input("Silk 100%");
        (published.CategoryId, published.Status) = (other, PublishStatus.Published);
        published.Variants =
        [
            new() { ColorName = "a", Stock = "1.5" },
            new() { ColorName = "b", Stock = "2" },
            new() { ColorName = "c", Stock = "9", IsActive = false },
        ];
        await Add(published);

        async Task<ShopProductPage> List(ShopProductFilter filter, int page = 1)
        {
            var found = (await Run(s => s.ListAsync(filter, page, Ct))).Value;
            (await Run(s => s.CountAsync(filter, Ct))).Value.ShouldBe(found.TotalCount);
            return found;
        }

        var first = await List(new());
        (first.TotalCount, first.Items.Count).ShouldBe((27, 25));
        var item = (await List(new(CategoryId: other))).Items.ShouldHaveSingleItem();
        (item.Name, item.CategoryName, item.PriceToman, item.Stock, item.CoverMediaId)
            .ShouldBe(("Silk 100%", "Sofa", 185_000m, 3.5m, null));
        (await List(new(), 2)).Items.Count.ShouldBe(2);
        (await List(new(), 3)).Items.ShouldBeEmpty();
        (await List(new(), int.MaxValue)).Items.ShouldBeEmpty();
        (await List(new(Status: PublishStatus.Draft))).TotalCount.ShouldBe(26);
        (await List(new(" velvet ۲"))).TotalCount.ShouldBe(8);
        (await List(new("100%"))).TotalCount.ShouldBe(1);
        (await List(new("%"))).TotalCount.ShouldBe(1);

        // Sold out is what a visitor sees: a colour that is hidden does not count.
        var soldOut = Input("Lace", stock: "0");
        soldOut.Variants = [new() { ColorName = "a", Stock = "0" }, new() { ColorName = "b", Stock = "4", IsActive = false }];
        await Add(soldOut);
        (await List(new(OnlySoldOut: true))).Items.ShouldHaveSingleItem().Name.ShouldBe("Lace");
    }

    [Fact]
    public async Task Delete_RemovesColoursAndImagesAndIsAudited()
    {
        var input = Input();
        input.ImageIds = [await AddImage()];
        var id = await Add(input);

        (await Run(s => s.DeleteAsync(id, Ct))).IsSuccess.ShouldBeTrue();

        (await Query(db => db.Set<ShopProductVariant>().CountAsync(Ct))).ShouldBe(0);
        (await Query(db => db.Set<ShopProductImage>().CountAsync(Ct))).ShouldBe(0);
        (await Query(db => db.Set<AuditLog>().Where(l => l.EntityId == id).Select(l => l.Action).ToListAsync(Ct)))
            .ShouldBe(["ShopProduct.StatusChanged", "ShopProduct.Deleted"], ignoreOrder: true);
    }

    [Fact]
    public async Task CategoryWithProducts_CannotBeDeleted()
    {
        await Add(Input());

        await using var session = database.Host.Open(_tenant);
        var categories = session.Services.GetRequiredService<ShopCategoryService>();
        (await categories.DeleteAsync(_category, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("shop.category.has_products");
        (await categories.ListAsync(Ct)).Value.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ProductOfAnotherTenant_IsNotFound()
    {
        var id = await Add(Input());
        var other = Guid.CreateVersion7();
        var input = await Get(id);
        input.CategoryId = await AddCategory("Mine", other);

        (await Run(s => s.GetAsync(id, Ct), other)).Error.ShouldNotBeNull().Code.ShouldBe("shop.product.not_found");
        (await Save(input, id, other)).Error.ShouldNotBeNull().Code.ShouldBe("shop.product.not_found");
        (await Run(s => s.DeleteAsync(id, Ct), other)).Error.ShouldNotBeNull().Code.ShouldBe("shop.product.not_found");
        (await Run(s => s.ListAsync(new(), 1, Ct), other)).Value.TotalCount.ShouldBe(0);
        (await Run(s => s.CountAsync(new(), Ct), other)).Value.ShouldBe(0);

        // Nor can a product go into the category of another tenant.
        (await Save(Input("Other"), tenant: other)).Error.ShouldNotBeNull().Code.ShouldBe("shop.category.not_found");
    }

    [Fact]
    public async Task Roles_EditorEditsButOnlyTheOwnerDeletes()
    {
        var id = await Add(Input());

        database.Host.User.Role = Roles.TenantEditor;
        (await Save(await Get(id), id)).IsSuccess.ShouldBeTrue();
        (await Run(s => s.DeleteAsync(id, Ct))).Error.ShouldNotBeNull().Code.ShouldBe("identity.access.denied");

        database.Host.User.Role = null;
        (await Run(s => s.ListAsync(new(), 1, Ct))).IsSuccess.ShouldBeFalse();
        (await Run(s => s.GetAsync(id, Ct))).IsSuccess.ShouldBeFalse();
        (await Save(Input("x"))).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task ProductPages_ExistForAShopOnly()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var shop = await cms.CreateTenant(vertical: Vertical.FabricShop);
        await cms.CreateUser("09121110051", Roles.TenantEditor, tenantId: shop);
        await cms.CreateUser("09121110052", Roles.TenantOwner);
        var (seller, baker) = (cms.Client(), cms.Client());
        await SignIn(seller, "09121110051");
        await SignIn(baker, "09121110052");

        foreach (var page in new[] { "/shop/products", "/shop/products?q=a&page=2&status=9", "/shop/products/new" })
        {
            (await seller.GetAsync(page, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, page);
            (await baker.GetAsync(page, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound, page);
        }
    }

    private Task<string[]> StockAudit(Guid variant) =>
        Query(db => db.Set<AuditLog>()
            .Where(l => l.EntityId == variant && l.Action == "ShopProductVariant.StockChanged")
            .Select(l => l.DetailsJson)
            .ToArrayAsync(Ct));
}
