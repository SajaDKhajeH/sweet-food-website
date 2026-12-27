using System.Runtime.CompilerServices;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MudBlazor;
using Orak.Modules.Shop.Services;
using Orak.Web.Cms.Components.Pages.Shop;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.ComponentTests;

/// <summary>Who gives money back reads in the dialog itself how it has to go back (SHOP.md §4.1).</summary>
[Trait("Feature", "F-SHP-64")]
public sealed class RefundWayTests : IAsyncDisposable
{
    private const string Way = "Through the company";

    // The dialogs are only opened here, nothing is saved.
    private readonly MediaTestContext _context = new((services, _) =>
    {
        services.AddSingleton((OrderService)RuntimeHelpers.GetUninitializedObject(typeof(OrderService)));
        services.AddSingleton((OrderReturnService)RuntimeHelpers.GetUninitializedObject(typeof(OrderReturnService)));
    });

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    [Theory]
    [InlineData(Way)]
    [InlineData(null)]
    public async Task Cancel_SaysHowTheMoneyGoesBack(string? way)
    {
        await Shows<CancelDialog>(new() { { d => d.Id, Guid.Empty }, { d => d.Question, "Cancel?" }, { d => d.Way, way } }, way);
    }

    [Theory]
    [InlineData(Way)]
    [InlineData(null)]
    public async Task Refund_SaysHowTheMoneyGoesBack(string? way)
    {
        await Shows<RefundDialog>(new() { { d => d.Id, Guid.Empty }, { d => d.AmountToman, 1000 }, { d => d.Way, way } }, way);
    }

    [Theory]
    [InlineData(Way)]
    [InlineData(null)]
    public async Task RefundOfAReturn_SaysHowTheMoneyGoesBack(string? way)
    {
        await Shows<ReturnRefundDialog>(new() { { d => d.Id, Guid.Empty }, { d => d.AmountToman, 1000 }, { d => d.Way, way } }, way);
    }

    [Fact]
    public void Way_IsSaidOncePerCompanyAndNeverForACard()
    {
        var texts = _context.Services.GetRequiredService<IStringLocalizer<SharedResource>>();

        OrderTexts.RefundWay(texts, ["Zarinpal", "CardToCard"]).ShouldBeNull();
        OrderTexts.RefundWay(texts, ["Zarinpal", "SnappPay", "SnappPay"]).ShouldBe(OrderTexts.RefundWay(texts, "SnappPay"));
        OrderTexts.RefundWay(texts, ["SnappPay", "Digipay"])
            .ShouldBe($"{OrderTexts.RefundWay(texts, "SnappPay")} {OrderTexts.RefundWay(texts, "Digipay")}");
    }

    private async Task Shows<TDialog>(DialogParameters<TDialog> parameters, string? way)
        where TDialog : IComponent
    {
        await _context.Dialogs.InvokeAsync(() => _context.DialogService.ShowAsync<TDialog>("Money", parameters, ActionDialog.Options));

        _context.Dialogs.Find("form").ShouldNotBeNull();
        _context.Dialogs.FindAll(".mud-alert").Select(a => a.TextContent.Trim()).ShouldBe(way is null ? [] : [way]);
    }
}
