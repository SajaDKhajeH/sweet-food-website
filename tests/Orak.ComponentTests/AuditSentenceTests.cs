using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Orak.Modules.Platform.Services;
using Orak.Web.Cms.Components.Pages.Platform;
using Orak.Web.Common;

namespace Orak.ComponentTests;

/// <summary>The audit log in words, also for entries from before it said what they are about.</summary>
[Trait("Feature", "F-PLT-07")]
[Trait("Feature", "F-CNT-17")]
public sealed class AuditSentenceTests : IAsyncDisposable
{
    private readonly MediaTestContext _context = new();

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    [Fact]
    public void Entry_BecomesOneSentence()
    {
        For("ShopProductVariant.StockChanged", ("name", "Linen Red"), ("from", "0"), ("to", "1200.5"))
            .ShouldBe("تغییر موجودی: Linen Red، از ۰ به ۱٬۲۰۰٫۵");
        For("ShopProduct.StatusChanged", ("name", "Linen 2"), ("from", "-"), ("to", "Draft")).ShouldBe("تغییر وضعیت محصول: Linen ۲، به پیش‌نویس");
        For("ShopProduct.StatusChanged", ("from", "Draft"), ("to", "Published")).ShouldBe("تغییر وضعیت محصول، از پیش‌نویس به منتشر شده");
        For("Order.StatusChanged", ("code", "SH-1"), ("status", "Shipped")).ShouldBe("تغییر وضعیت سفارش: SH-1، به ارسال شده");
        For("User.LoginSucceeded").ShouldBe("ورود به پنل");

        // As the entries named the only shop there was, before there were two kinds of it.
        For("Tenant.Created", ("vertical", "Shop")).ShouldBe(For("Tenant.Created", ("vertical", "FabricShop")));

        // Neither an unknown action nor an unknown state breaks the page.
        For("Something.New", ("from", "a"), ("to", "7")).ShouldContain("Something.New");
    }

    [Fact]
    public void Rest_HasALabelForWhatTheSentenceLeavesOut()
    {
        AuditSentence.Rest(Localizer, Entry("Order.Cancelled", ("code", "SH-1"), ("wasPaid", "True")))
            .ShouldBe([("پرداخت شده بود", "بله")]);

        For("SewingStep.Recorded", ("code", "SH-1"), ("stage", "Fitting")).ShouldBe("ثبت مرحله دوخت: SH-1");
        AuditSentence.Rest(Localizer, Entry("SewingStep.Recorded", ("code", "SH-1"), ("stage", "Fitting"))).ShouldBe([("مرحله", "پرو")]);

        For("ProductReview.Rejected", ("name", "Velvet"), ("rating", "1"), ("reason", "Advertising")).ShouldContain("Velvet");
        AuditSentence.Rest(Localizer, Entry("ProductReview.Rejected", ("name", "Velvet"), ("rating", "1"), ("reason", "Advertising")))
            .Select(d => d.Item2).ShouldBe(["۱", "تبلیغ است"], ignoreOrder: true);
    }

    private IStringLocalizer<SharedResource> Localizer => _context.Services.GetRequiredService<IStringLocalizer<SharedResource>>();

    private string For(string action, params (string Key, string Value)[] details) => AuditSentence.For(Localizer, Entry(action, details));

    private static AuditItem Entry(string action, params (string Key, string Value)[] details) =>
        new(Guid.Empty, DateTimeOffset.UnixEpoch, action, null, null, null, null, details.ToDictionary(d => d.Key, d => d.Value));
}
