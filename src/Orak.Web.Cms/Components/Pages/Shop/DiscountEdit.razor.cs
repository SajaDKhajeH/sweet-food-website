using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class DiscountEdit : IDisposable
{
    private const string TimeExample = "\u06F1\u06F8:\u06F3\u06F0";

    /// <summary>From here on the owner is asked whether the number is right.</summary>
    private const decimal LargePercent = 50;

    // The preview and the form share one database context.
    private readonly SemaphoreSlim _database = new(1, 1);
    private DiscountForm? _stored;
    private DiscountChoices? _choices;

    /// <summary>The kind of a new one, as in <see cref="DiscountNames.Kinds"/>.</summary>
    [Parameter]
    public string? Word { get; set; }

    /// <summary>A stored one that a new one is to be like.</summary>
    [SupplyParameterFromQuery(Name = "from")]
    public Guid? From { get; set; }

    protected override string List => "/shop/discounts";

    private string DateExample => JalaliDate.Format(Today);

    private DateOnly Today => TehranTime.DayOf(Clock.GetUtcNow());

    private bool IsLarge => Input!.Kind == DiscountKind.Quantity
        ? Input.Tiers.Any(t => IsLargePercent(t.Percent))
        : Input.ValueKind == DiscountValueKind.Percent && IsLargePercent(Input.Percent);

    public void Dispose() => _database.Dispose();

    protected override string? NameOf(DiscountInput input) => input.Name;

    protected override (string Title, string Question) AskToDelete(string name) =>
        (L["Cms.Discount.DeleteTitle"], L["Cms.Discount.DeleteQuestion", name]);

    protected override async Task<Result> PrepareAsync()
    {
        Errors.Name(nameof(DiscountInput.Tiers), L["Cms.Discount.Tiers"]);
        var choices = await DiscountService.ListChoicesAsync(CancellationToken.None);
        _choices = choices.IsSuccess ? choices.Value : null;
        return choices;
    }

    protected override async Task<Result<DiscountInput>> StartAsync()
    {
        if (From is { } from)
        {
            // The time of the first one is over or its own, and a code is there only once.
            var stored = await DiscountService.GetAsync(from, CancellationToken.None);
            if (!stored.IsSuccess)
            {
                return Result.Failure<DiscountInput>(stored.Error!);
            }

            var copy = stored.Value.Input;
            (copy.StartDate, copy.StartTime, copy.EndDate, copy.EndTime, copy.Code, copy.IsActive) = (null, null, null, null, null, true);
            return Result.Success(copy);
        }

        var known = DiscountNames.Kinds.FirstOrDefault(k => k.Word == Word);
        if (known.Word is null)
        {
            Navigation.NavigateTo("/shop/discounts/new", replace: true);
            return Result.Success(new DiscountInput());
        }

        return Result.Success(new DiscountInput { Kind = known.Kind, SaleUnit = DiscountService.UsualUnit, Tiers = [new DiscountTierInput(), new DiscountTierInput()] });
    }

    protected override async Task<Result<DiscountInput>> ReadAsync(Guid id)
    {
        var stored = await DiscountService.GetAsync(id, CancellationToken.None);
        if (!stored.IsSuccess)
        {
            return Result.Failure<DiscountInput>(stored.Error!);
        }

        _stored = stored.Value;
        return Result.Success(_stored.Input);
    }

    // Finished even if the page is closed meanwhile: the user has pressed the button.
    protected override Task<Result> StoreAsync(DiscountInput input) =>
        AloneAsync(async () => (Result)await DiscountService.SaveAsync(Id, input, CancellationToken.None));

    protected override Task<Result> RemoveAsync(Guid id) => AloneAsync(() => DiscountService.DeleteAsync(id, CancellationToken.None));

    private static string WordOf(DiscountKind kind) => DiscountNames.Kinds.First(k => k.Kind == kind).Word;

    private static bool IsLargePercent(string? text) => PersianNumber.TryParse(text, out var percent) && percent >= LargePercent;

    private Task<DiscountPreview?> PreviewAsync() => AloneAsync(async () =>
        await DiscountService.PreviewAsync(Input!, CancellationToken.None) is { IsSuccess: true } preview ? preview.Value : null);

    private async Task EndAsync()
    {
        if (await ConfirmDialog.AskAsync(
                Dialogs, L["Cms.Discount.End"], L["Cms.Discount.EndQuestion", StoredName ?? string.Empty], L["Cms.Discount.End"], isDangerous: true)
            && await RunAsync(() => AloneAsync(() => DiscountService.EndAsync(Id!.Value, CancellationToken.None))))
        {
            Snackbar.Add(L["Cms.Discount.EndDone"].Value, Severity.Success);
            Leave(List);
        }
    }

    private void CreateCode()
    {
        Input!.Code = DiscountCode.Create();
        Errors.Clear(nameof(Input.Code));
    }

    private void AddTier() => Input!.Tiers.Add(new DiscountTierInput());

    private void RemoveTier(int index) => Input!.Tiers.RemoveAt(index);

    /// <param name="days">The first day included.</param>
    private void EndAfter(int days) => EndOn(FirstDay().AddDays(days - 1));

    private void EndWithMonth() => EndOn(JalaliDate.AddMonths(JalaliDate.StartOfMonth(FirstDay()), 1).AddDays(-1));

    private void EndOn(DateOnly day)
    {
        (Input!.EndDate, Input.EndTime) = (JalaliDate.Format(day), null);
        Errors.Clear(nameof(Input.EndDate));
        Errors.Clear(nameof(Input.EndTime));
    }

    private DateOnly FirstDay() => JalaliDate.TryParse(Input!.StartDate, out var start) && start > Today ? start : Today;

    private async Task<T> AloneAsync<T>(Func<Task<T>> action)
    {
        await _database.WaitAsync();
        try
        {
            return await action();
        }
        finally
        {
            _database.Release();
        }
    }
}
