using System.Security.Claims;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Cms;
using Orak.Web.Cms.Components.Help;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Cms.Help;
using Orak.Web.Common;

namespace Orak.ComponentTests;

/// <summary>The help of the panel: what is found, who sees it, and that it leaves the page below it alone.</summary>
[Trait("Feature", "F-CNT-20")]
[Trait("Feature", "F-CNT-22")]
public sealed partial class HelpTests : IAsyncDisposable
{
    private readonly MediaTestContext _context = new();

    private static readonly string[] OfClothes = ["change-size", "size-chart", "sewn-to-measure", "sewing-stages", "size-back", "sewing-deposit", "collect-rest"];

    // As people type it on a phone.
    public static TheoryData<string, string[]> Questions => new()
    {
        { "new-order", ["سفارش جدید اومده", "کد رهگیری پست", "چطور بفرستم"] },
        { "phone-order", ["سفارش تلفنی", "مشتری حضوری خرید", "کارت به کارت"] },
        { "buyer-says-paid", ["پول از حساب مشتری کم شده", "پرداخت ناموفق", "مشتری میگه واریز کرده"] },
        { "cancel-and-refund", ["لغو سفارش", "پس دادن پول", "کنسل کردن"] },
        { "returned-goods", ["مرجوعی", "کالا رو پس آورده", "پارچه خراب بود"] },
        { "change-size", ["سایز اشتباه", "لباس کوچیک بود", "تعویض"] },
        { "size-chart", ["جدول سایز", "راهنمای سایز", "سایزبندی"] },
        { "sewn-to-measure", ["دوخت سفارشی", "با اندازه مشتری بدوزم", "خیاطی"] },
        { "sewing-stages", ["لباسم چی شد", "مرحله دوخت", "عکس پرو بذارم"] },
        { "size-back", ["سایز تموم شده", "خبرم کن", "منتظر سایز"] },
        { "sewing-deposit", ["بیعانه بگیرم", "پیش پرداخت", "هزینه دوخت"] },
        { "collect-rest", ["بقیه پول", "باقیمانده", "تسویه"] },
        { "new-product", ["اضافه کردن محصول", "کالای جدید", "دسته‌بندی بسازم"] },
        { "price-and-stock", ["گرون کردن", "تغییر قیمت", "موجودی تموم شد"] },
        { "product-not-visible", ["محصول نشون نمیده", "پیش‌نویس", "محصولم توی سایت نیست"] },
        { "good-photo", ["عکس بذارم", "آپلود عکس", "عکاسی"] },
        { "hide-product", ["حذف محصول", "پاک کردن کالا", "دیگه نمیفروشم"] },
        { "raise-all-prices", ["همه قیمت‌ها", "افزایش قیمت", "درصد گرون کنم"] },
        { "new-discount", ["کد تخفیف", "حراج", "فروش ویژه"] },
        { "reviews", ["نظر مشتری رو تایید کنم", "کامنت بد گذاشته", "جواب نظر"] },
        { "announcement", ["تعطیلی", "اطلاعیه", "عید تعطیلیم"] },
        { "sales-report", ["چقدر فروختم", "گزارش فروش", "درآمد این ماه"] },
        { "contact-and-logo", ["لوگو", "آدرس مغازه", "شماره تماس"] },
        { "shipping-price", ["هزینه پست", "ارسال رایگان", "پیک"] },
        { "terms-and-returns", ["قوانین", "شرایط بازگشت", "درباره ما"] },
        { "payment-gateway", ["درگاه زرین پال", "اینماد", "کد پذیرنده"] },
        { "instalments", ["اسنپ پی", "دیجی‌پی", "خرید قسطی"] },
        { "staff-account", ["کارمند", "شاگرد", "دسترسی به فروشنده بدم"] },
        { "change-password", ["رمز", "پسورد عوض کنم", "فراموشی رمز"] },
        { "studio-new-request", ["درخواست جدید اومده", "پیگیری مشتری", "قرارداد بستیم"] },
        { "studio-private-link", ["لینک فیلم بفرستم", "واترمارک", "مهلت لینک تموم شده"] },
        { "studio-phone-request", ["مشتری تلفنی", "از اینستاگرام پیام داده", "ثبت دستی"] },
        { "studio-add-film", ["آپلود فیلم", "ویدیو بذارم", "نگاوید"] },
        { "studio-add-work", ["نمونه‌کار جدید", "آلبوم عکس", "عکس عروسی بذارم"] },
        { "studio-home-page", ["عکس صفحه اصلی", "درباره ما", "دکمه رزرو نوبت"] },
        { "studio-site-texts", ["نظر مشتری", "خدمات و قیمت", "سوال پرتکرار"] },
        { "studio-contact-and-logo", ["لوگو", "شماره تلفن", "آدرس آتلیه"] },
        { "studio-staff-account", ["منشی", "دسترسی به همکار", "حساب عکاس"] },
    };

    [Fact]
    public void Questions_AreThereForEveryTopic() =>
        Questions.Select(q => q.Data.Item1).ShouldBe(HelpCatalog.Topics.Keys, ignoreOrder: true);

    [Theory]
    [MemberData(nameof(Questions))]
    public void Search_EverydayWords_FindsTheTopicAmongTheFirstThree(string slug, string[] questions)
    {
        Work(slug.StartsWith("studio-", StringComparison.Ordinal) ? Vertical.Studio
            : OfClothes.Contains(slug) ? Vertical.ClothingShop : Vertical.FabricShop);
        foreach (var question in questions)
        {
            Library().Search(question, Owner).Take(3).Select(t => t.Slug).ShouldContain(slug, question);
        }
    }

    [Fact]
    public void Search_NonsenseOrNothing_FindsNothing()
    {
        Library().Search("ققققق", Owner).ShouldBeEmpty();
        Library().Search("  ", Owner).ShouldBeEmpty();
        Library().Search(null, Owner).ShouldBeEmpty();
    }

    [Fact]
    public void Topics_OfTheOwner_AreHiddenFromTheStaff()
    {
        var editor = UserIn(Roles.TenantEditor);

        Library().Find("staff-account", editor).ShouldBeNull();
        Library().Find("staff-account", Owner).ShouldNotBeNull();
        Library().Search("کارمند", editor).ShouldNotContain(t => t.Slug == "staff-account");
        Library().GroupsFor(editor).SelectMany(g => g.Topics).Select(t => t.Slug).ShouldContain("new-order");
        Library().GroupsFor(Owner).SelectMany(g => g.Topics).Count().ShouldBe(HelpCatalog.Topics.Count);
    }

    [Fact]
    public void Topics_OfAnotherVertical_DoNotExist()
    {
        Work(Vertical.Bakery);

        var slugs = Library().GroupsFor(Owner).SelectMany(g => g.Topics).Select(t => t.Slug).ToList();

        slugs.ShouldContain("change-password");
        slugs.ShouldNotContain("new-order");
        slugs.ShouldNotContain("studio-new-request");
    }

    [Theory]
    [InlineData(Vertical.FabricShop, "new-order", "studio-private-link")]
    [InlineData(Vertical.Studio, "studio-private-link", "new-order")]
    public void Topics_OfAShopAndAStudio_AreNotMixed(Vertical vertical, string own, string other)
    {
        Work(vertical);

        var slugs = Library().GroupsFor(Owner).SelectMany(g => g.Topics).Select(t => t.Slug).ToList();

        slugs.ShouldContain(own);
        slugs.ShouldContain("change-password");
        slugs.ShouldNotContain(other);
        slugs.Exists(s => s.StartsWith("studio-", StringComparison.Ordinal)).ShouldBe(vertical == Vertical.Studio);
    }

    [Fact]
    [Trait("Feature", "F-PLT-15")]
    public void ShopWithoutFabric_HasTheHelpOfAShop_WithoutAWordOfFabric()
    {
        // Everything exists while no site is known, in the words for fabric.
        var ofFabric = Library().GroupsFor(Owner).SelectMany(g => g.Topics)
            .Where(t => !t.Slug.StartsWith("studio-", StringComparison.Ordinal) && !OfClothes.Contains(t.Slug)).ToDictionary(t => t.Slug);
        Work(Vertical.GeneralShop);

        var topics = Library().GroupsFor(Owner).SelectMany(g => g.Topics).ToList();

        topics.Select(t => t.Slug).ShouldBe(ofFabric.Keys, ignoreOrder: true);
        var localizer = _context.Services.GetRequiredService<IStringLocalizer<SharedResource>>();
        var texts = topics.Select(t => t.Title)
            .Concat(topics.SelectMany(t => t.Steps.Select(s => s.Text).Concat(t.Notes.SelectMany(n => new[] { n.When, n.Text })))
                .Select(text => string.Concat(HelpText.Parts(text, localizer).Select(p => p.Text))))
            .Concat(HelpCatalog.Pages.Where(p => _context.Services.GetRequiredService<CmsRoutes>().Exists(p.Path)).Select(Library().IntroOf));
        texts.Where(text => FabricWord().IsMatch(text)).ShouldBeEmpty();

        // The others are the same, word for word.
        topics.Count(t => !t.Steps.Select(s => s.Text).SequenceEqual(ofFabric[t.Slug].Steps.Select(s => s.Text))
            || !t.Notes.SequenceEqual(ofFabric[t.Slug].Notes)).ShouldBe(2);
        ofFabric["new-product"].ShouldBe(HelpCatalog.Topics["new-product"]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-51")]
    public void ShopForClothes_IsToldAboutSizes_AndSeesClothes()
    {
        Work(Vertical.ClothingShop);

        var topics = Library().GroupsFor(Owner).SelectMany(g => g.Topics).ToDictionary(t => t.Slug);

        topics.Keys.ShouldContain("size-chart");
        topics.Keys.ShouldNotContain(slug => slug.StartsWith("studio-", StringComparison.Ordinal));
        topics["new-product"].Steps.ShouldContain(s => s.Text.Contains("{Cms.Garment.Stock}"));
        topics["new-product"].Steps.Select(s => s.Image).ShouldContain("product-colors-clothing");
        // One without a picture of its own shows that of every other shop, and a note without words of its own says the same.
        topics["raise-all-prices"].Steps.ShouldBe(HelpCatalog.Topics["raise-all-prices"].Steps);
        topics.Values.SelectMany(t => t.Steps.Select(s => s.Text).Concat(t.Notes.Select(n => n.Text)))
            .Where(text => text.Contains("پارچه")).ShouldBeEmpty();
        Library().IntroOf(HelpCatalog.PageAt("/shop/categories")!).ShouldContain("مانتو");
    }

    [Theory]
    [Trait("Feature", "F-PLT-15")]
    [InlineData(".General")]
    [InlineData(".Clothing")]
    public void TextsForAShopWithoutFabric_NameNone(string ending)
    {
        var localizer = _context.Services.GetRequiredService<IStringLocalizer<SharedResource>>();

        var texts = localizer.GetAllStrings(includeParentCultures: true).Where(s => s.Name.EndsWith(ending, StringComparison.Ordinal)).ToList();

        texts.ShouldNotBeEmpty();
        texts.Where(s => FabricWord().IsMatch(s.Value)).ShouldBeEmpty();
        texts.Where(s => localizer[s.Name[..^ending.Length]].ResourceNotFound).ShouldBeEmpty();
    }

    // The word for a metre is also the end of the one for "less".
    [GeneratedRegex("پارچه|(?<!ک)متر")]
    private static partial Regex FabricWord();

    [Fact]
    public void Text_WithTheNameOfAButton_ShowsItsWords()
    {
        var line = _context.Render<HelpLine>(p => p.Add(l => l.Text, "a {Cms.Form.Save} b"));

        line.Find("b").TextContent.ShouldBe(Text("Cms.Form.Save"));
        line.Markup.ShouldNotContain("{");
    }

    [Fact]
    public async Task Sheet_OpensTheQuestionsOfThePage_AndAnswersThere()
    {
        Go("/shop/orders");
        var shown = Show();

        Links().First().TextContent.ShouldBe(HelpCatalog.Topics["new-order"].Title);
        await Links().First().ClickAsync(new MouseEventArgs());

        _context.Dialogs.FindAll(".help-steps > li").Count.ShouldBe(HelpCatalog.Topics["new-order"].Steps.Count);
        // It is the page of the topic already.
        _context.Dialogs.FindAll(".help-go").ShouldBeEmpty();
        Path.ShouldBe("/shop/orders");

        await _context.Dialogs.FindAll(".help-sheet__bar button")[^1].ClickAsync(new MouseEventArgs());
        await shown;
    }

    [Fact]
    public async Task Sheet_BackButtonOfThePhone_ClosesItStepByStep_WithoutTheQuestionOfTheForm()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        Go("/shop/products/new");
        var form = _context.Render<CmsForm>(p => p.Add(f => f.Model, new object()).Add(f => f.Errors, new FormErrors(_context.Services.GetRequiredService<IStringLocalizer<SharedResource>>())));
        await _context.Renderer.Dispatcher.InvokeAsync(form.Instance.Touch);
        var shown = Show();
        await Links().First().ClickAsync(new MouseEventArgs());

        Go("/shop/products");
        Path.ShouldBe("/shop/products/new");
        _context.Dialogs.FindAll(".help-steps").ShouldBeEmpty();
        Links().ShouldNotBeEmpty();

        Go("/shop/products");
        await shown;
        Path.ShouldBe("/shop/products/new");
        _context.Dialogs.FindAll(".mud-dialog").ShouldBeEmpty();
        form.Instance.IsDirty.ShouldBeTrue();
    }

    [Fact]
    public void Sheet_OpenedForATopic_ShowsItAndTheWayToItsPage()
    {
        Go("/");
        _ = Show("terms-and-returns");

        _context.Dialogs.Find("#help-title").TextContent.ShouldBe(HelpCatalog.Topics["terms-and-returns"].Title);
        _context.Dialogs.Find("a.help-go").GetAttribute("href").ShouldBe("/shop/pages");
    }

    [Fact]
    [Trait("Feature", "F-CNT-23")]
    public void Support_IsOfferedOnlyWhenThereIsSomewhereToAsk()
    {
        _context.Render<HelpSupport>().Markup.Trim().ShouldBeEmpty();

        _context.Support.Contact = new SupportContact("02112345678", null);
        _context.Render<HelpSupport>().FindAll("a").Select(a => a.GetAttribute("href")).ShouldBe(["tel:02112345678"]);

        _context.Support.Contact = new SupportContact("02112345678", "https://example.ir/chat");
        Go("/shop/orders");
        _ = Show();
        var write = _context.Dialogs.FindAll(".help-support a")[1];
        write.GetAttribute("href").ShouldBe("https://example.ir/chat");
        write.GetAttribute("rel").ShouldBe("noopener noreferrer");
    }

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    private static ClaimsPrincipal Owner => UserIn(Roles.TenantOwner);

    private string Path => new Uri(Navigation.Uri).AbsolutePath;

    private NavigationManager Navigation => _context.Services.GetRequiredService<NavigationManager>();

    private static ClaimsPrincipal UserIn(string role) => new(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));

    private void Work(Vertical vertical) =>
        _context.Tenants.Set(new TenantInfo(Guid.NewGuid(), "site", "Site", vertical, TenantStatus.Active, null));

    private void Go(string path) => Navigation.NavigateTo(path);

    private HelpLibrary Library() => _context.Services.GetRequiredService<HelpLibrary>();

    private string Text(string key) => _context.Services.GetRequiredService<IStringLocalizer<SharedResource>>()[key];

    private IReadOnlyList<IElement> Links() => _context.Dialogs.FindAll("button.help-topic");

    private Task Show(string? slug = null)
    {
        var sheet = _context.Services.GetRequiredService<HelpSheet>();
        var shown = _context.Renderer.Dispatcher.InvokeAsync(() => sheet.ShowAsync(Owner, slug));
        _context.Dialogs.WaitForElement(".help-sheet");
        return shown;
    }
}
