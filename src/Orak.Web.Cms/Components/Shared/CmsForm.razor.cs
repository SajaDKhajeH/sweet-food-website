using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>
/// A form that asks before typed text is lost and cannot be typed into before it works. Whether something was changed
/// is seen in two ways: the browser says that somebody types, and the model differs from what it was.
/// </summary>
public sealed partial class CmsForm
{
    private object? _knownModel;
    private string _clean = string.Empty;
    private bool _isTouched;
    private bool _isReleased;

    /// <summary>What the fields are bound to. Another object means that the form starts over.</summary>
    [Parameter, EditorRequired]
    public object Model { get; set; } = null!;

    [Parameter, EditorRequired]
    public FormErrors Errors { get; set; } = null!;

    [Parameter, EditorRequired]
    public EventCallback OnSave { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    public bool IsDirty => !_isReleased && (_isTouched || Snapshot() != _clean);

    private EventCallback<ChangeEventArgs> Touched =>
        _isTouched ? default : EventCallback.Factory.Create<ChangeEventArgs>(this, Touch);

    /// <summary>Something was changed that is not in the model, such as a text that is still in the browser.</summary>
    public void Touch() => _isTouched = true;

    /// <summary>It was saved, or is given up: leaving the page asks nothing.</summary>
    public void Release()
    {
        _isReleased = true;
        StateHasChanged();
    }

    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_knownModel, Model))
        {
            _knownModel = Model;
            _clean = Snapshot();
            _isTouched = _isReleased = false;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Errors is { IsNew: true, All: [var first, ..] })
        {
            Errors.IsNew = false;
            await FocusAsync(first.Field);
        }
        else if (firstRender)
        {
            await CallAsync("orak.showHash");
        }
    }

    // Null means the summary.
    private Task FocusAsync(string? field) => CallAsync("orak.focusField", field);

    private async Task CallAsync(string function, params object?[] arguments)
    {
        try
        {
            await Js.InvokeVoidAsync(function, arguments);
        }
        catch (JSDisconnectedException)
        {
            // The page was closed.
        }
    }

    private async Task AskAsync(LocationChangingContext context)
    {
        if (!IsDirty || Help.Takes(context))
        {
            return;
        }

        if (await ConfirmDialog.AskAsync(
            Dialogs,
            L["Cms.Form.UnsavedTitle"],
            L["Cms.Form.UnsavedQuestion"],
            L["Cms.Form.Leave"],
            isDangerous: true,
            cancelText: L["Cms.Form.Stay"]))
        {
            Release();
        }
        else
        {
            context.PreventNavigation();
        }
    }

    private string Snapshot() => JsonSerializer.Serialize(Model, Model.GetType());
}
