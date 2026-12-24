using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>The stages of garments that are sewn to measure, and their private photos (SHOP.md §12.7, ADR-0027).</summary>
public sealed class SewingTests(PlatformEntitiesTests.Database database)
    : IClassFixture<PlatformEntitiesTests.Database>, IAsyncLifetime
{
    private Guid _tenant;
    private Guid _sewn;
    private Guid _ready;
    private Guid _shipping;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private TenancyHost Host => database.Host;

    public async ValueTask InitializeAsync()
    {
        (Host.User.Role, Host.User.UserId) = (Roles.TenantOwner, Guid.CreateVersion7());

        // A real one: only those are cleaned up.
        var tenant = Tenant.Create("Sewing", $"t{Guid.NewGuid():N}", Vertical.ClothingShop).Value;
        await using (var session = Host.Open())
        {
            using var platform = session.Services.GetRequiredService<IPlatformOperationScope>().Begin();
            session.Db.Add(tenant);
            await session.Db.SaveChangesAsync(Ct);
        }

        _tenant = tenant.Id;
        var category = (await Run<ShopCategoryService, Result<Guid>>(
            s => s.SaveAsync(null, new ShopCategoryInput { Name = "Clothes", Status = PublishStatus.Published }, Ct))).Value;
        var coat = (await Run<ShopProductService, Result<Guid>>(s => s.SaveAsync(
            null,
            new ShopProductInput
            {
                Name = "Coat",
                CategoryId = category,
                PriceToman = "185000",
                Status = PublishStatus.Published,
                SaleUnit = SaleUnit.Piece,
                QuantityStep = "1",
                AskedMeasures = [BodyMeasure.Bust],
                PreparationDays = "10",
                Variants =
                [
                    new() { ColorName = "Red", SizeName = SizeNames.MadeToMeasure, Stock = "50" },
                    new() { ColorName = "Red", SizeName = "40", Stock = "50" },
                ],
            },
            Ct))).Value;
        var variants = await Run<OrakDbContext, Dictionary<string, Guid>>(
            db => db.Set<ShopProductVariant>().Where(v => v.ProductId == coat).ToDictionaryAsync(v => v.SizeName!, v => v.Id, Ct));
        (_sewn, _ready) = (variants[SizeNames.MadeToMeasure], variants["40"]);
        _shipping = (await Run<ShippingMethodService, Result<Guid>>(
            s => s.SaveAsync(null, new ShippingMethodInput { Name = "Post", PriceToman = "0" }, Ct))).Value;
    }

    public ValueTask DisposeAsync()
    {
        (Host.User.Role, Host.User.UserId) = (null, null);
        return ValueTask.CompletedTask;
    }

    [Fact]
    [Trait("Feature", "F-SHP-60")]
    public async Task List_HasWhatIsPaidAndNotSent_TheOldestFirst()
    {
        var first = await Order(_sewn, _ready);
        Host.Clock.Advance(TimeSpan.FromHours(1));
        var second = await Order(_sewn, _sewn);
        await Order(_ready);
        (await Record(await Garment(second, 1), SewingStage.Sewing)).ShouldBeNull();

        var all = await List(SewingQueue.All);
        all.Jobs.Select(j => (j.OrderId, j.Stage)).ShouldBe([(first, null), (second, null), (second, SewingStage.Sewing)]);
        all.Jobs[0].ShouldSatisfyAllConditions(
            j => (j.BuyerName, j.ProductName, j.ColorName, j.Quantity).ShouldBe(("Sara", "Coat", "Red", 1m)),
            j => j.Measures.ToString().ShouldBe("2:92.5"));
        all.Counts.ShouldBe(
            new Dictionary<SewingQueue, int> { [SewingQueue.All] = 3, [SewingQueue.Waiting] = 2, [SewingQueue.Sewing] = 1 }, ignoreOrder: true);
        (await List(SewingQueue.Waiting)).Jobs.Count.ShouldBe(2);
        (await List(SewingQueue.Sewing)).Jobs.ShouldHaveSingleItem().LineId.ShouldBe(await Garment(second, 1));
        (await List(SewingQueue.Ready)).Jobs.ShouldBeEmpty();

        (await Orders(s => s.AdvanceAsync(second, OrderStatus.Shipped, "1234", Ct))).IsSuccess.ShouldBeTrue();
        (await Orders(s => s.CancelAsync(first, OrderCancelReason.Other, Ct))).IsSuccess.ShouldBeTrue();
        (await List(SewingQueue.All)).Counts[SewingQueue.All].ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-SHP-54")]
    [Trait("Feature", "F-SHP-60")]
    public async Task PaidInPart_IsSewnAllTheSame_AndTheListSaysWhatIsOwed()
    {
        var order = await Order(_sewn);
        await Run<OrakDbContext, int>(db => db.Set<Order>().Where(o => o.Id == order)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.RestRial, 500_000m), Ct));

        (await List(SewingQueue.All)).Jobs.ShouldHaveSingleItem().RestToman.ShouldBe(50_000);
        (await Record(await Garment(order), SewingStage.Ready)).ShouldBeNull();

        // Being ready pays nothing.
        (await Orders(s => s.AdvanceAsync(order, OrderStatus.Shipped, "1234", Ct))).Error!.Code.ShouldBe(ShopErrors.RestUnpaid.Code);
    }

    [Fact]
    [Trait("Feature", "F-SHP-60")]
    public async Task FirstStage_BeginsThePreparationOfTheOrder()
    {
        var order = await Order(_sewn);
        (await StatusOf(order)).ShouldBe(OrderStatus.Paid);

        (await Record(await Garment(order), SewingStage.Cutting)).ShouldBeNull();
        (await StatusOf(order)).ShouldBe(OrderStatus.Preparing);
        (await Record(await Garment(order), SewingStage.Sewing)).ShouldBeNull();

        var file = (await Orders(s => s.GetAsync(order, Ct))).Value;
        file.History.Count(e => e.Kind == OrderEventKind.Preparing).ShouldBe(1);

        // Taking it back does not begin the order anew.
        (await Undo(order)).ShouldBeNull();
        (await Undo(order)).ShouldBeNull();
        (await StatusOf(order)).ShouldBe(OrderStatus.Preparing);
        (await Single(order)).Stage.ShouldBeNull();
        (await Undo(Guid.CreateVersion7(), isStep: true)).ShouldBe("shop.sewing.conflict");
    }

    [Fact]
    [Trait("Feature", "F-SHP-60")]
    public async Task Stages_OnlyGoOn_AndMayBeLeftOut()
    {
        var order = await Order(_sewn);
        var line = await Garment(order);

        (await Record(line, SewingStage.Sewing, " \u0627\u0644\u064A ")).ShouldBeNull();
        (await Record(line, SewingStage.Sewing)).ShouldBe("shop.sewing.conflict");
        (await Record(line, SewingStage.Cutting)).ShouldBe("shop.sewing.conflict");
        (await Record(line, null)).ShouldBe("shop.sewing.stage_required");
        (await Record(line, (SewingStage)9)).ShouldBe("shop.sewing.stage_required");
        (await Record(line, SewingStage.Fitting, new string('x', SewingStepInput.NoteMaxLength + 1))).ShouldBe("shop.catalog.text_too_long");
        (await Record(line, SewingStage.Ready)).ShouldBeNull();

        var garment = await Single(order);
        garment.Steps.Select(s => (s.Stage, s.Note)).ShouldBe([(SewingStage.Ready, null), (SewingStage.Sewing, "\u0627\u0644\u06CC")]);

        // Only the latest one can be taken back.
        (await Undo(garment.Steps[1].Id, isStep: true)).ShouldBe("shop.sewing.conflict");
        (await Undo(order)).ShouldBeNull();
        (await Single(order)).Stage.ShouldBe(SewingStage.Sewing);
    }

    [Fact]
    [Trait("Feature", "F-SHP-60")]
    public async Task WhatIsNotSewn_OrNotThereAnyMore_HasNoStages()
    {
        var order = await Order(_sewn, _ready);
        (await Record(await Garment(order, 1), SewingStage.Cutting)).ShouldBe("shop.sewing.not_found");
        (await Record(Guid.CreateVersion7(), SewingStage.Cutting)).ShouldBe("shop.sewing.not_found");
        (await Garments(order)).Count.ShouldBe(1);

        (await Record(await Garment(order), SewingStage.Cutting, "Before")).ShouldBeNull();
        (await Orders(s => s.AdvanceAsync(order, OrderStatus.Shipped, "1234", Ct))).IsSuccess.ShouldBeTrue();
        (await Record(await Garment(order), SewingStage.Sewing)).ShouldBe("shop.sewing.closed");
        (await Undo(order)).ShouldBe("shop.sewing.closed");

        // What the buyer reads can still be corrected.
        var garment = await Single(order);
        garment.IsOpen.ShouldBeFalse();
        (await Update(garment.Steps[0], "After")).ShouldBeNull();
        (await Single(order)).Steps[0].Note.ShouldBe("After");
    }

    [Fact]
    [Trait("Feature", "F-SHP-60")]
    public async Task GivenBackAsAWhole_LeavesTheList()
    {
        var order = await Order(_sewn, _sewn);
        await GiveBack(order);

        (await List(SewingQueue.All)).Jobs.ShouldHaveSingleItem().LineId.ShouldBe(await Garment(order, 1));
        (await Record(await Garment(order), SewingStage.Cutting)).ShouldBe("shop.sewing.closed");
        (await Garments(order)).Select(g => g.IsOpen).ShouldBe([false, true]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-60")]
    public async Task TwoPeopleAtOnce_DoNotOverwriteEachOther()
    {
        var order = await Order(_sewn);
        var line = await Garment(order);
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Record(line, SewingStage.Cutting)));
        results.Count(r => r is null).ShouldBe(1);
        results.OfType<string>().ShouldAllBe(r => r == "shop.sewing.conflict");
        (await StatusOf(order)).ShouldBe(OrderStatus.Preparing);

        // A photo alone is a change as well.
        var seen = (await Single(order)).Steps[0];
        (await Update(seen, null, await AddPhoto())).ShouldBeNull();
        (await Update(seen, "Other")).ShouldBe("shop.sewing.conflict");
        (await Single(order)).Steps[0].ShouldSatisfyAllConditions(s => s.Note.ShouldBeNull(), s => s.Photos.Count.ShouldBe(1));
    }

    [Fact]
    [Trait("Feature", "F-SHP-60")]
    public async Task ShippedAtTheSameTime_HasEitherTheStageOrTheParcel()
    {
        for (var i = 0; i < 5; i++)
        {
            var order = await Order(_sewn);
            var line = await Garment(order);
            (await Record(line, SewingStage.Cutting)).ShouldBeNull();

            var record = Record(line, SewingStage.Sewing);
            var ship = Orders(s => s.AdvanceAsync(order, OrderStatus.Shipped, "1234", Ct));
            await Task.WhenAll(record, ship);

            // Whoever came second was told so.
            var isShipped = await StatusOf(order) == OrderStatus.Shipped;
            (await ship).IsSuccess.ShouldBe(isShipped);
            (await Single(order)).Stage.ShouldBe(await record is null ? SewingStage.Sewing : SewingStage.Cutting);
            (await record is null or "shop.sewing.closed").ShouldBeTrue();
        }
    }

    [Theory]
    [Trait("Feature", "F-SHP-60")]
    [InlineData(Vertical.FabricShop)]
    [InlineData(Vertical.GeneralShop)]
    public async Task OtherShops_HaveNoneOfIt(Vertical vertical)
    {
        const string Code = "shop.sewing.not_found";
        var order = await Order(_sewn);
        var line = await Garment(order);

        (await Sewing(s => s.ListAsync(SewingQueue.All, 1, Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);
        (await Sewing(s => s.GetAsync(order, Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);
        (await Sewing(s => s.RecordAsync(line, new() { Stage = SewingStage.Cutting }, Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);
        (await Sewing(s => s.UpdateAsync(line, new(), Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);
        (await Sewing(s => s.UndoAsync(line, Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);
        (await Sewing(s => s.UploadPhotoAsync("a.png", Picture(), Ct), vertical: vertical)).Error!.Code.ShouldBe(Code);
    }

    [Fact]
    [Trait("Feature", "F-SHP-60")]
    public async Task AnotherShop_AndWhoeverIsNotOfTheStaff_GetNothing()
    {
        var photo = await AddPhoto();
        var order = await Order(_sewn);
        var line = await Garment(order);
        (await Record(line, SewingStage.Cutting, null, photo)).ShouldBeNull();
        var step = (await Single(order)).Steps[0];

        var other = Guid.CreateVersion7();
        (await Sewing(s => s.ListAsync(SewingQueue.All, 1, Ct), other)).Value.Jobs.ShouldBeEmpty();
        (await Sewing(s => s.GetAsync(order, Ct), other)).Value.ShouldBeEmpty();
        (await Sewing(s => s.RecordAsync(line, new() { Stage = SewingStage.Sewing }, Ct), other)).Error!.Code.ShouldBe("shop.sewing.not_found");
        (await Sewing(s => s.UpdateAsync(step.Id, new() { Version = step.Version }, Ct), other)).Error!.Code.ShouldBe("shop.sewing.conflict");
        (await Sewing(s => s.UndoAsync(step.Id, Ct), other)).Error!.Code.ShouldBe("shop.sewing.conflict");
        (await Sewing(s => s.OpenPhotoAsync(photo, "thumb", true, Ct), other)).ShouldBeNull();

        Host.User.Role = Roles.TenantEditor;
        (await Sewing(s => s.ListAsync(SewingQueue.All, 1, Ct))).IsSuccess.ShouldBeTrue();
        await using (var file = (await Sewing(s => s.OpenPhotoAsync(photo, "thumb", true, Ct))).ShouldNotBeNull().Content)
        {
            file.Length.ShouldBeGreaterThan(0);
        }

        Host.User.Role = null;
        Result[] refused =
        [
            await Sewing<Result>(async s => await s.ListAsync(SewingQueue.All, 1, Ct)),
            await Sewing<Result>(async s => await s.GetAsync(order, Ct)),
            await Sewing(s => s.RecordAsync(line, new() { Stage = SewingStage.Sewing }, Ct)),
            await Sewing(s => s.UpdateAsync(step.Id, new() { Version = step.Version }, Ct)),
            await Sewing(s => s.UndoAsync(step.Id, Ct)),
            await Sewing<Result>(async s => await s.UploadPhotoAsync("a.png", Picture(), Ct)),
        ];
        refused.ShouldAllBe(r => r.Error!.Code == "identity.access.denied");
        (await Sewing(s => s.OpenPhotoAsync(photo, "thumb", true, Ct))).ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-SHP-61")]
    public async Task Photo_IsNeitherInTheLibraryNorOnTheSite()
    {
        var photo = await AddPhoto();
        var order = await Order(_sewn);
        (await Record(await Garment(order), SewingStage.Cutting, null, photo)).ShouldBeNull();

        (await Run<IMediaLibrary, int>(async l => (await l.ListAsync(null, 1, Ct)).Value.TotalCount)).ShouldBe(0);
        (await Run<IMediaLibrary, bool>(async l => (await l.DeleteAsync(photo, Ct)).IsSuccess)).ShouldBeFalse();
        (await Run<IMediaReader, MediaFile?>(r => r.OpenAsync(photo, "thumb", true, Ct))).ShouldBeNull();
        (await Run<IMediaReader, int>(async r => (await r.FindAsync([photo], Ct)).Count)).ShouldBe(0);

        // Nothing of the site can take it, and no garment one of the library.
        (await Run<ShopCategoryService, Result<Guid>>(
            s => s.SaveAsync(null, new ShopCategoryInput { Name = "Stolen", ImageMediaId = photo }, Ct))).IsSuccess.ShouldBeFalse();
        var ofTheSite = (await Run<IMediaService, Result<Guid>>(s => s.UploadAsync("a.png", Picture(), Ct))).Value;
        (await Record(await Garment(order), SewingStage.Sewing, null, ofTheSite)).ShouldBe("shop.sewing.photo_gone");
        (await Sewing(s => s.OpenPhotoAsync(ofTheSite, "thumb", true, Ct))).ShouldBeNull();
        (await Single(order)).Stage.ShouldBe(SewingStage.Cutting);
    }

    [Fact]
    [Trait("Feature", "F-SHP-61")]
    public async Task Photos_StayInTheirOrder_AndBelongToOneStep()
    {
        Guid[] photos = [await AddPhoto(), await AddPhoto(), await AddPhoto()];
        var order = await Order(_sewn, _sewn);
        (await Record(await Garment(order), SewingStage.Cutting, null, photos)).ShouldBeNull();
        var step = (await Garments(order))[0].Steps[0];
        step.Photos.ShouldBe(photos);

        (await Record(await Garment(order, 1), SewingStage.Cutting, null, photos[0])).ShouldBe("shop.sewing.photo_gone");
        (await Update(step, null, photos[2], photos[0])).ShouldBeNull();
        step = (await Garments(order))[0].Steps[0];
        step.Photos.ShouldBe([photos[2], photos[0]]);

        (await Update(step, null, [.. Enumerable.Range(0, SewingStepInput.MaxPhotos + 1).Select(_ => Guid.CreateVersion7())]))
            .ShouldBe("shop.sewing.too_many_photos");
        (await Update(step, null, Guid.CreateVersion7())).ShouldBe("shop.sewing.photo_gone");
        (await Garments(order))[0].Steps[0].Photos.ShouldBe([photos[2], photos[0]]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-61")]
    public async Task Photo_ThatNothingShows_IsRemovedADayLater()
    {
        var (kept, taken, undone, unused) = (await AddPhoto(), await AddPhoto(), await AddPhoto(), await AddPhoto());
        var order = await Order(_sewn);
        (await Record(await Garment(order), SewingStage.Cutting, null, kept, taken)).ShouldBeNull();
        (await Update((await Single(order)).Steps[0], null, kept)).ShouldBeNull();
        (await Record(await Garment(order), SewingStage.Sewing, null, undone)).ShouldBeNull();
        (await Undo(order)).ShouldBeNull();

        await CleanUp();
        (await Stored()).ShouldBe([kept, taken, undone, unused], ignoreOrder: true);

        Host.Clock.Advance(TimeSpan.FromHours(25));
        var fresh = await AddPhoto();
        await CleanUp();
        (await Stored()).ShouldBe([kept, fresh], ignoreOrder: true);

        Task CleanUp() => Run<MediaCleanup, bool>(async c =>
        {
            await c.RunAsync(Ct);
            return true;
        });

        Task<List<Guid>> Stored() => Run<OrakDbContext, List<Guid>>(db => db.Set<MediaAsset>().Select(a => a.Id).ToListAsync(Ct));
    }

    [Fact]
    [Trait("Feature", "F-SHP-62")]
    public async Task Buyer_IsToldOnlyWhatWasRecorded()
    {
        var order = await Order(_sewn, _ready, _sewn);
        (await Orders(s => s.AdvanceAsync(order, OrderStatus.Preparing, null, Ct))).IsSuccess.ShouldBeTrue();
        (await Seen()).ShouldSatisfyAllConditions(o => o.Sewing.ShouldBeEmpty(), o => o.State.Sewing.ShouldBeNull());

        (await Record(await Garment(order), SewingStage.Cutting)).ShouldBeNull();
        (await Seen()).ShouldSatisfyAllConditions(
            o => o.Sewing.ShouldHaveSingleItem().Steps.ShouldHaveSingleItem().Stage.ShouldBe(SewingStage.Cutting),
            o => o.State.Sewing.ShouldBe(new BuyerSewingState(null)));

        (await Record(await Garment(order, 2), SewingStage.Cutting)).ShouldBeNull();
        (await Seen()).State.Sewing.ShouldBe(new BuyerSewingState(SewingStage.Cutting));

        // Of a parcel on its way only the history is left.
        (await Orders(s => s.AdvanceAsync(order, OrderStatus.Shipped, "1234", Ct))).IsSuccess.ShouldBeTrue();
        (await Seen()).ShouldSatisfyAllConditions(o => o.Sewing.Count.ShouldBe(2), o => o.State.Sewing.ShouldBeNull());

        async Task<BuyerOrder> Seen()
        {
            var token = (await Orders(s => s.GetAsync(order, Ct))).Value.AccessToken;
            return (await Run<OrderReader, BuyerOrder?>(r => r.FindAsync(token, null, Ct))).ShouldNotBeNull();
        }
    }

    private static MemoryStream Picture() => new(TestImages.Png(40, 30));

    private async Task<Guid> AddPhoto() => (await Sewing(s => s.UploadPhotoAsync("a.png", Picture(), Ct))).Value;

    /// <summary>One that was ordered by phone and is paid.</summary>
    private async Task<Guid> Order(params Guid[] variants)
    {
        var result = await Run<ManualOrderService, Result<Guid>>(s => s.PlaceAsync(
            Guid.CreateVersion7(),
            new()
            {
                Source = OrderSource.Phone,
                Lines = [.. variants.Select(LineOf)],
                Recipient = new()
                {
                    FullName = "Sara",
                    Mobile = "09121112233",
                    Province = "\u0641\u0627\u0631\u0633",
                    City = "Shiraz",
                    Address = "Street 1",
                    PostalCode = "7123456789",
                },
                ShippingMethodId = _shipping,
                IsPaid = true,
                PaymentMethod = ManualPaymentMethod.Cash,
            },
            Ct));
        result.Error.ShouldBeNull();
        return result.Value;

        ManualOrderLineInput LineOf(Guid variant)
        {
            var line = new ManualOrderLineInput { VariantId = variant, Quantity = "1" };
            if (variant == _sewn)
            {
                line.Measures[BodyMeasure.Bust] = "92.5";
            }

            return line;
        }
    }

    private async Task GiveBack(Guid order)
    {
        var form = (await Run<OrderReturnService, Result<OrderReturnForm>>(s => s.StartAsync(order, Ct))).Value.Input;
        form.Reason = OrderReturnReason.Other;
        (form.Lines[0].Quantity, form.Lines[0].AmountToman) = ("1", "1000");
        (await Run<OrderReturnService, Result>(s => s.CreateAsync(order, form, Ct))).Error.ShouldBeNull();
    }

    private Task<Guid> Garment(Guid order, int index = 0) => Run<OrakDbContext, Guid>(
        db => db.Set<OrderLine>().Where(l => l.OrderId == order).OrderBy(l => l.LineNumber).Skip(index).Select(l => l.Id).FirstAsync(Ct));

    private async Task<string?> Record(Guid line, SewingStage? stage, string? note = null, params Guid[] photos) =>
        (await Sewing(s => s.RecordAsync(line, new() { Stage = stage, Note = note, Photos = [.. photos] }, Ct))).Error?.Code;

    private async Task<string?> Update(SewingGarmentStep step, string? note, params Guid[] photos) =>
        (await Sewing(s => s.UpdateAsync(step.Id, new() { Note = note, Photos = [.. photos], Version = step.Version }, Ct))).Error?.Code;

    /// <summary>The latest stage of the only garment of an order, or a certain step.</summary>
    private async Task<string?> Undo(Guid id, bool isStep = false)
    {
        var step = isStep ? id : (await Single(id)).Steps[0].Id;
        return (await Sewing(s => s.UndoAsync(step, Ct))).Error?.Code;
    }

    private async Task<SewingGarment> Single(Guid order) => (await Garments(order)).ShouldHaveSingleItem();

    private async Task<IReadOnlyList<SewingGarment>> Garments(Guid order) => (await Sewing(s => s.GetAsync(order, Ct))).Value;

    private async Task<SewingPage> List(SewingQueue queue) => (await Sewing(s => s.ListAsync(queue, 1, Ct))).Value;

    private Task<OrderStatus> StatusOf(Guid order) =>
        Run<OrakDbContext, OrderStatus>(db => db.Set<Order>().Where(o => o.Id == order).Select(o => o.Status).SingleAsync(Ct));

    private Task<T> Orders<T>(Func<OrderService, Task<T>> action) => Run(action);

    private Task<T> Sewing<T>(Func<SewingService, Task<T>> action, Guid? tenant = null, Vertical vertical = Vertical.ClothingShop) =>
        Run(action, tenant, vertical);

    /// <summary>With the kind of the site known, as a request of its panel has it.</summary>
    private async Task<T> Run<TService, T>(Func<TService, Task<T>> action, Guid? tenant = null, Vertical vertical = Vertical.ClothingShop)
        where TService : notnull
    {
        await using var session = Host.Open();
        session.Services.GetRequiredService<ITenantContextAccessor>()
            .Set(new TenantInfo(tenant ?? _tenant, "sewing", "Sewing", vertical, TenantStatus.Active, null));
        return await action(session.Services.GetRequiredService<TService>());
    }
}
