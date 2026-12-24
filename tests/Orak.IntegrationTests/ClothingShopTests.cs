using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>What the staff of a shop for clothing keeps: size charts, sizes and products worn together (SHOP.md §12).</summary>
public sealed class ClothingShopTests(PlatformEntitiesTests.Database database)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private readonly Guid _tenant = Guid.CreateVersion7();
    private Guid _category;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (Roles.TenantOwner, Guid.CreateVersion7());
        _category = await AddCategory(_tenant);
    }

    public ValueTask DisposeAsync()
    {
        (database.Host.User.Role, database.Host.User.UserId) = (null, null);
        return ValueTask.CompletedTask;
    }

    [Fact]
    [Trait("Feature", "F-SHP-51")]
    public async Task SizeChart_IsKeptAsTyped()
    {
        var id = (await SaveChart(null, Chart("Coats"))).Value;

        var stored = (await Charts(s => s.GetAsync(id, Ct))).Value;
        (stored.Name, stored.Kind, stored.Note).ShouldBe(("Coats", SizeChartKind.Body, "Take one more"));
        stored.Measures.ShouldBe([BodyMeasure.Bust, BodyMeasure.Waist]);
        stored.Rows.Select(r => (r.Size, r.Values.GetValueOrDefault(BodyMeasure.Bust), r.Values.GetValueOrDefault(BodyMeasure.Waist)))
            .ShouldBe([("38", "\u06F8\u06F8", "\u06F7\u06F2\u066B\u06F5"), ("40", "\u06F9\u06F2", null)]);

        var item = (await Charts(s => s.ListAsync(Ct))).Value.ShouldHaveSingleItem();
        item.Sizes.ShouldBe(["38", "40"]);
        item.ShouldSatisfyAllConditions(i => i.Id.ShouldBe(id), i => i.Name.ShouldBe("Coats"));
    }

    [Fact]
    [Trait("Feature", "F-SHP-51")]
    public async Task SizeChart_IsShownFromTheSmallestSize_AndHasRoomForLongNames()
    {
        var input = Chart("Coats");
        input.Rows = [Row("40", "92"), Row("XL", "110"), Row("36", "84"), Row("S", "80")];
        var id = (await SaveChart(null, input)).Value;
        (await Charts(s => s.GetAsync(id, Ct))).Value.Rows.Select(r => r.Size).ShouldBe(["36", "40", "S", "XL"]);

        // Words stay as they were.
        input = Chart("Shirts");
        input.Measures = [.. MeasureValues.Known];
        input.Rows = [.. Enumerable.Range(0, SizeChartInput.MaxRows).Select(i => new SizeChartRowInput
        {
            Size = $"{(char)('\u0622' + SizeChartInput.MaxRows - i)}{new string('\u0628', SizeNames.MaxLength - 1)}",
            Values = MeasureValues.Known.ToDictionary(m => m, string? (_) => "249.5"),
        })];
        id = (await SaveChart(null, input)).Value;
        (await Charts(s => s.GetAsync(id, Ct))).Value.Rows.Select(r => r.Size).ShouldBe(input.Rows.Select(r => r.Size));
    }

    [Fact]
    [Trait("Feature", "F-SHP-51")]
    public async Task SizeChart_WithMistakes_NamesTheirFields()
    {
        var input = Chart(" ");
        (input.Kind, input.Rows) = (default,
        [
            Row("38", "9"), Row("38", "90"), Row("*", "90"), Row("44", null), Row("46", "90.55"),
        ]);

        var details = (await SaveChart(null, input)).Error.ShouldNotBeNull().Details.ShouldNotBeNull();

        details.Count.ShouldBeGreaterThan(0);
        (await Codes(c => c.Name = " ")).ShouldBe("shop.catalog.name_required");
        (await Codes(c => c.Name = new string('x', SizeChartInput.NameMaxLength + 1))).ShouldBe("shop.catalog.text_too_long");
        (await Codes(c => c.Kind = default)).ShouldBe("shop.size_chart.kind_required");
        (await Codes(c => c.Rows = [])).ShouldBe("shop.size_chart.empty");
        (await Codes(c => c.Measures = [])).ShouldNotBeNull();
        (await Codes(c => c.Rows = [Row("38", "9")])).ShouldBe("shop.size.measure_invalid");
        (await Codes(c => c.Rows = [Row("38", null)])).ShouldBe("shop.size.measure_invalid");
        (await Codes(c => c.Rows = [Row("*", "90")])).ShouldBe("shop.size.name_invalid");
        (await Codes(c => c.Rows = [Row("xl", "90"), Row("XL", "94")])).ShouldBe("shop.size.name_repeated");
        (await Codes(c => c.Rows = [.. Enumerable.Range(1, SizeChartInput.MaxRows + 1).Select(i => Row($"{i}", "90"))])).ShouldBe("shop.garment.too_many_sizes");
        (await Charts(s => s.ListAsync(Ct))).Value.ShouldBeEmpty();

        async Task<string?> Codes(Action<SizeChartInput> spoil)
        {
            var chart = Chart("Spoiled");
            spoil(chart);
            return (await SaveChart(null, chart)).Error?.Code;
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-51")]
    public async Task SizeChart_OfTwoPeopleAtOnce_IsNotOverwritten()
    {
        var id = (await SaveChart(null, Chart("Coats"))).Value;
        var (one, other) = ((await Charts(s => s.GetAsync(id, Ct))).Value, (await Charts(s => s.GetAsync(id, Ct))).Value);
        one.Note = "First";
        other.Note = "Second";

        (await SaveChart(id, one)).IsSuccess.ShouldBeTrue();
        (await SaveChart(id, other)).IsSuccess.ShouldBeFalse();
        (await Charts(s => s.GetAsync(id, Ct))).Value.Note.ShouldBe("First");

        other.Version = null;
        (await SaveChart(id, other)).IsSuccess.ShouldBeFalse();
        (await SaveChart(null, Chart("Coats"))).Error!.Code.ShouldBe("shop.size_chart.name_taken");
    }

    [Fact]
    [Trait("Feature", "F-SHP-51")]
    public async Task SizeChart_OnAProduct_CannotBeDeleted()
    {
        var id = (await SaveChart(null, Chart("Coats"))).Value;
        var input = Coat();
        input.SizeChartId = id;
        var product = (await SaveProduct(null, input)).Value;
        (await Charts(s => s.ListAsync(Ct))).Value.Single().ProductCount.ShouldBe(1);
        (await Charts(s => s.DeleteAsync(id, Ct))).Error!.Code.ShouldBe("shop.size_chart.used");

        input = await Load(product);
        input.SizeChartId.ShouldBe(id);
        input.SizeChartId = null;
        (await SaveProduct(product, input)).IsSuccess.ShouldBeTrue();
        (await Charts(s => s.DeleteAsync(id, Ct))).IsSuccess.ShouldBeTrue();
        (await Charts(s => s.DeleteAsync(id, Ct))).Error!.Code.ShouldBe("shop.size_chart.not_found");
    }

    [Fact]
    [Trait("Feature", "F-SHP-51")]
    public async Task SizeChart_OfAnotherShop_IsNotFound()
    {
        var chart = (await SaveChart(null, Chart("Coats"))).Value;
        var product = (await SaveProduct(null, Coat())).Value;
        var stranger = Guid.CreateVersion7();
        var category = await AddCategory(stranger);

        (await Charts(s => s.GetAsync(chart, Ct), stranger)).Error!.Code.ShouldBe("shop.size_chart.not_found");
        (await Charts(s => s.DeleteAsync(chart, Ct), stranger)).Error!.Code.ShouldBe("shop.size_chart.not_found");
        (await Charts(s => s.ListAsync(Ct), stranger)).Value.ShouldBeEmpty();
        (await Products(s => s.ListMatchChoicesAsync(null, Ct), stranger)).Value.ShouldBeEmpty();

        var input = Coat();
        (input.CategoryId, input.SizeChartId) = (category, chart);
        (await Products(s => s.SaveAsync(null, input, Ct), stranger)).Error!.Code.ShouldBe("shop.size_chart.not_found");
        (input.SizeChartId, input.MatchIds) = (null, [product]);
        (await Products(s => s.SaveAsync(null, input, Ct), stranger)).Error!.Code.ShouldBe("shop.product.not_found");
    }

    [Theory]
    [Trait("Feature", "F-PLT-17")]
    [InlineData(Vertical.FabricShop)]
    [InlineData(Vertical.GeneralShop)]
    public async Task OtherShops_HaveNoneOfIt(Vertical vertical)
    {
        const string Code = "shop.size_chart.not_found";
        (await Charts(s => s.ListAsync(Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);
        (await Charts(s => s.GetAsync(Guid.CreateVersion7(), Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);
        (await Charts(s => s.SaveAsync(null, Chart("Coats"), Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);
        (await Charts(s => s.DeleteAsync(Guid.CreateVersion7(), Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);

        var input = Coat();
        (input.Fit, input.Variants) = (GarmentFit.Slim, [new() { ColorName = "Red", SizeName = "38", Stock = "1" }]);
        var id = (await Products(s => s.SaveAsync(null, input, Ct), vertical: vertical)).Value;
        var stored = (await Products(s => s.GetAsync(id, Ct), vertical: vertical)).Value;
        (stored.Fit, stored.Variants.Single().SizeName).ShouldBe((null, null));
    }

    [Fact]
    [Trait("Feature", "F-SHP-51")]
    public async Task SizeCharts_AreForTheStaffOnly()
    {
        var chart = (await SaveChart(null, Chart("Coats"))).Value;

        database.Host.User.Role = Roles.TenantEditor;
        (await SaveChart(null, Chart("Skirts"))).IsSuccess.ShouldBeTrue();
        (await Charts(s => s.DeleteAsync(chart, Ct))).Error!.Code.ShouldBe("identity.access.denied");

        database.Host.User.Role = null;
        (await Charts(s => s.ListAsync(Ct))).Error!.Code.ShouldBe("identity.access.denied");
        (await SaveChart(null, Chart("Trousers"))).Error!.Code.ShouldBe("identity.access.denied");
        (await Products(s => s.ListMatchChoicesAsync(null, Ct))).Error!.Code.ShouldBe("identity.access.denied");
    }

    [Fact]
    [Trait("Feature", "F-SHP-50")]
    public async Task Product_KeepsWhatWasSaidAboutTheGarment()
    {
        var scarf = Coat("Scarf");
        scarf.Variants = [new() { ColorName = "Red", Stock = "3" }];
        var match = (await SaveProduct(null, scarf)).Value;
        var input = Coat();
        (input.Fit, input.Stretch, input.Sheerness, input.ModelHeightCm, input.ModelSize) =
            (GarmentFit.Loose, GarmentStretch.Slight, GarmentSheerness.Opaque, "\u06F1\u06F7\u06F2", "38");
        (input.MatchIds, input.AskedMeasures, input.PreparationDays) = ([match], [BodyMeasure.Bust, BodyMeasure.Hip], "10");

        var id = (await SaveProduct(null, input)).Value;

        var stored = await Load(id);
        (stored.Fit, stored.Stretch, stored.Sheerness, stored.ModelHeightCm, stored.ModelSize, stored.PreparationDays)
            .ShouldBe((GarmentFit.Loose, GarmentStretch.Slight, GarmentSheerness.Opaque, "\u06F1\u06F7\u06F2", "38", "\u06F1\u06F0"));
        stored.AskedMeasures.ShouldBe([BodyMeasure.Bust, BodyMeasure.Hip]);
        stored.MatchIds.ShouldBe([match]);
        stored.Variants.Select(v => (v.ColorName, v.SizeName)).ShouldBe([("Red", "38"), ("Red", "40")]);
        (await Products(s => s.ListMatchChoicesAsync(id, Ct))).Value.Select(c => c.Id).ShouldBe([match]);

        // Not with itself.
        stored.MatchIds = [id];
        (await SaveProduct(id, stored)).Error!.Code.ShouldBe("shop.product.not_found");

        // One that is not offered any more is not kept where nobody can see it.
        scarf = await Load(match);
        scarf.Status = PublishStatus.Archived;
        (await SaveProduct(match, scarf)).IsSuccess.ShouldBeTrue();
        (await Load(id)).MatchIds.ShouldBeEmpty();

        // It does not hinder the other one from being deleted.
        (await Products(s => s.DeleteAsync(match, Ct))).IsSuccess.ShouldBeTrue();
        (await Load(id)).MatchIds.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Feature", "F-SHP-50")]
    public async Task Size_WithOrders_IsRetiredAndComesBackAsItself()
    {
        var id = (await SaveProduct(null, Coat())).Value;
        var before = await Load(id);
        await Order(before.Variants[0].Id!.Value);

        // 38 was ordered, 40 was not.
        var input = await Load(id);
        input.Variants = [new() { ColorName = "Red", SizeName = "42", Stock = "4" }];
        (await SaveProduct(id, input)).Error.ShouldBeNull();

        (await Load(id)).Variants.ShouldHaveSingleItem().SizeName.ShouldBe("42");
        var kept = (await Variants(id)).Single(v => v.SizeName == "38");
        (kept.Id, kept.IsActive, kept.StockQuantity).ShouldBe((before.Variants[0].Id!.Value, false, 0m));
        (await Variants(id)).ShouldNotContain(v => v.SizeName == "40");

        input = await Load(id);
        input.Variants.Add(new() { ColorName = "red", SizeName = "38", Stock = "7" });
        (await SaveProduct(id, input)).Error.ShouldBeNull();
        var back = (await Variants(id)).Single(v => v.SizeName == "38");
        (back.Id, back.IsActive, back.StockQuantity).ShouldBe((kept.Id, true, 7m));

        // The product itself stays as long as its orders.
        (await Products(s => s.DeleteAsync(id, Ct))).Error!.Code.ShouldBe("shop.product.ordered");
    }

    private static SizeChartInput Chart(string name) => new()
    {
        Name = name,
        Note = " Take one more ",
        Measures = [BodyMeasure.Waist, BodyMeasure.Bust],
        Rows =
        [
            new() { Size = "\u06F3\u06F8", Values = new() { [BodyMeasure.Bust] = "\u06F8\u06F8", [BodyMeasure.Waist] = "72.5", [BodyMeasure.Hip] = "96" } },
            Row("40", "92"),
        ],
    };

    private static SizeChartRowInput Row(string size, string? bust) => new() { Size = size, Values = new() { [BodyMeasure.Bust] = bust } };

    private ShopProductInput Coat(string name = "Coat") => new()
    {
        Name = name,
        CategoryId = _category,
        PriceToman = "185000",
        SaleUnit = SaleUnit.Piece,
        QuantityStep = "1",
        Variants = [new() { ColorName = "Red", SizeName = "38", Stock = "2" }, new() { ColorName = "Red", SizeName = "40", Stock = "3" }],
    };

    private async Task<Guid> AddCategory(Guid tenant) => (await Run<ShopCategoryService, Result<Guid>>(
        s => s.SaveAsync(null, new ShopCategoryInput { Name = "Clothes" }, Ct), tenant)).Value;

    private async Task<ShopProductInput> Load(Guid id) => (await Products(s => s.GetAsync(id, Ct))).Value;

    private Task<List<ShopProductVariant>> Variants(Guid product) => Run<OrakDbContext, List<ShopProductVariant>>(
        db => db.Set<ShopProductVariant>().AsNoTracking().Where(v => v.ProductId == product).ToListAsync(Ct));

    /// <summary>One of it, sold in the shop.</summary>
    private async Task Order(Guid variant) => (await Run<ManualOrderService, Result<Guid>>(s => s.PlaceAsync(
        Guid.CreateVersion7(),
        new()
        {
            Source = OrderSource.InStore,
            Lines = [new() { VariantId = variant, Quantity = "1" }],
            PaymentMethod = ManualPaymentMethod.Cash,
        },
        Ct))).Error.ShouldBeNull();

    private Task<Result<Guid>> SaveChart(Guid? id, SizeChartInput input) => Charts(s => s.SaveAsync(id, input, Ct));

    private Task<Result<Guid>> SaveProduct(Guid? id, ShopProductInput input) => Products(s => s.SaveAsync(id, input, Ct));

    private Task<T> Charts<T>(Func<SizeChartService, Task<T>> action, Guid? tenant = null, Vertical vertical = Vertical.ClothingShop) =>
        Run(action, tenant, vertical);

    private Task<T> Products<T>(Func<ShopProductService, Task<T>> action, Guid? tenant = null, Vertical vertical = Vertical.ClothingShop) =>
        Run(action, tenant, vertical);

    /// <summary>With the kind of the site known, as a request of its panel has it.</summary>
    private async Task<T> Run<TService, T>(Func<TService, Task<T>> action, Guid? tenant = null, Vertical vertical = Vertical.ClothingShop)
        where TService : notnull
    {
        await using var session = database.Host.Open();
        session.Services.GetRequiredService<ITenantContextAccessor>()
            .Set(new TenantInfo(tenant ?? _tenant, "clothes", "Clothes", vertical, TenantStatus.Active, null));
        return await action(session.Services.GetRequiredService<TService>());
    }
}
