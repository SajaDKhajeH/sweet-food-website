using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.SharedKernel.Results;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>The page of one thing of a list, for a new one as well.</summary>
/// <typeparam name="TInput">The form as its service gives and takes it.</typeparam>
public abstract class EditPage<TInput> : FormPage
    where TInput : class, new()
{
    /// <summary>Null on the page for a new one.</summary>
    [Parameter]
    public Guid? Id { get; set; }

    protected TInput? Input { get; private set; }

    /// <summary>What it was called when it was read; null while it is new.</summary>
    protected string? StoredName { get; private set; }

    /// <summary>The address of the list, as it was left.</summary>
    protected string Back => Lists.Of(List);

    /// <summary>The path of the list.</summary>
    protected abstract string List { get; }

    protected abstract string? NameOf(TInput input);

    /// <returns>The form of a new one.</returns>
    protected virtual Task<Result<TInput>> StartAsync() => Task.FromResult(Result.Success(new TInput()));

    protected abstract Task<Result<TInput>> ReadAsync(Guid id);

    protected abstract Task<Result> StoreAsync(TInput input);

    protected abstract Task<Result> RemoveAsync(Guid id);

    /// <returns>The title and the text of the question before it is deleted.</returns>
    protected abstract (string Title, string Question) AskToDelete(string name);

    /// <summary>What the page needs besides the thing itself.</summary>
    protected virtual Task<Result> PrepareAsync() => Task.FromResult(Result.Success());

    protected virtual void TellSaved(TInput input) => Snackbar.Add(L["Cms.Form.Saved"].Value, Severity.Success);

    protected override Task OnInitializedAsync() => LoadAsync();

    protected async Task LoadAsync()
    {
        LoadError = null;
        var prepared = await PrepareAsync();
        if (!prepared.IsSuccess)
        {
            LoadError = L[prepared.Error!.MessageKey];
            return;
        }

        if (Id is not { } id)
        {
            var started = await StartAsync();
            (Input, LoadError) = started.IsSuccess ? (started.Value, (string?)null) : (null, L[started.Error!.MessageKey].Value);
            return;
        }

        var stored = await ReadAsync(id);
        if (stored.IsSuccess)
        {
            StoredName = NameOf(stored.Value);
            Input = stored.Value;
        }
        else
        {
            LoadError = L[stored.Error!.MessageKey];
        }
    }

    protected async Task<bool> SaveAsync()
    {
        if (!await RunAsync(() => StoreAsync(Input!)))
        {
            return false;
        }

        TellSaved(Input!);
        Leave(List);
        return true;
    }

    protected async Task DeleteAsync()
    {
        var (title, question) = AskToDelete(StoredName ?? string.Empty);
        if (await ConfirmDialog.AskAsync(Dialogs, title, question, L["Cms.Form.Delete"], isDangerous: true)
            && await RunAsync(() => RemoveAsync(Id!.Value)))
        {
            Snackbar.Add(L["Cms.Form.Deleted"].Value, Severity.Success);
            Leave(List);
        }
    }
}
