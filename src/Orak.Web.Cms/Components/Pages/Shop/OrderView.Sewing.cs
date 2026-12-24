using Microsoft.AspNetCore.Components;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>The part about garments that are sewn to measure.</summary>
public sealed partial class OrderView
{
    private IReadOnlyList<SewingGarment> _garments = [];

    [Inject]
    private SewingService Sewing { get; set; } = null!;

    /// <summary>What was begun and not finished, for a question before the parcel leaves. Whoever records nothing is not asked.</summary>
    private string? Unfinished => string.Join(
        L["Public.List.Separator"],
        _garments.Where(g => g is { IsOpen: true, Stage: not (null or SewingStage.Ready) }).Select(NameOf)) is { Length: > 0 } names ? names : null;

    private async Task LoadSewingAsync() => _garments =
        _file!.Details.Lines.Any(l => l.SizeName == SizeNames.MadeToMeasure)
        && await Sewing.GetAsync(Id, CancellationToken.None) is { IsSuccess: true } found
            ? found.Value
            : [];

    private Task RecordStageAsync(SewingGarment garment) => RunAsync(() => ShowAsync<SewingStepDialog>(
        L["Cms.Sewing.Save"],
        new()
        {
            { d => d.LineId, garment.LineId },
            { d => d.Garment, NameOf(garment) },
            { d => d.Reached, garment.Stage },
            { d => d.OrderId, Id },
            { d => d.RestToman, _file!.Details.OwesRest ? _file.Details.RestToman : 0 },
        },
        L["Cms.Sewing.Recorded"]));

    private Task EditStageAsync(SewingGarment garment, SewingGarmentStep step) => RunAsync(() => ShowAsync<SewingStepDialog>(
        L["Cms.Sewing.EditOf", SewingTexts.For(L, step.Stage)],
        new()
        {
            { d => d.StepId, step.Id },
            { d => d.Garment, NameOf(garment) },
            { d => d.Input, new SewingStepInput { Stage = step.Stage, Note = step.Note, Photos = [.. step.Photos], Version = step.Version } },
        },
        L["Cms.Form.Saved"]));

    private Task UndoStageAsync(SewingGarmentStep step) => RunAsync(async () =>
        await ConfirmDialog.AskAsync(
            Dialogs,
            L["Cms.Sewing.Undo"],
            L["Cms.Sewing.UndoQuestion", SewingTexts.For(L, step.Stage)],
            L["Cms.Sewing.Undo"],
            isDangerous: true)
        && Tell(await Sewing.UndoAsync(step.Id, CancellationToken.None)));

    private string NameOf(SewingGarment garment) => GoodsNames.Full(L, garment.ProductName, garment.ColorName, null);
}
