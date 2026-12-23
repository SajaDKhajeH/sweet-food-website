using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Results;
using Orak.Web.Cms.Components.Layout;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>
/// A page with a list whose filter and page number live in the address, so that "back" returns to the same list.
/// </summary>
public abstract class ListPage : ComponentBase
{
    private bool _isLoading;
    private bool _isStale;

    [Inject]
    protected IStringLocalizer<SharedResource> L { get; set; } = null!;

    [Inject]
    protected NavigationManager Navigation { get; set; } = null!;

    [Inject]
    protected ListAddresses Lists { get; set; } = null!;

    [Inject]
    protected PageProgress Progress { get; set; } = null!;

    protected string? LoadError { get; private set; }

    /// <summary>The path of the page, without a query.</summary>
    protected abstract string Path { get; }

    protected override Task OnParametersSetAsync()
    {
        Lists.Remember(Path);
        return ReloadAsync();
    }

    /// <summary>
    /// Reads the list. The address can change while the last one is still being read, and the database context does one
    /// thing at a time: the call that is under way then reads once more.
    /// </summary>
    protected async Task ReloadAsync()
    {
        _isStale = true;
        if (_isLoading)
        {
            return;
        }

        using var progress = Progress.Start();
        _isLoading = true;
        try
        {
            while (_isStale)
            {
                _isStale = false;
                LoadError = await LoadAsync() is { IsSuccess: false } failed ? L[failed.Error!.MessageKey].Value : null;
            }
        }
        finally
        {
            _isLoading = false;
        }
    }

    /// <summary>Does something else with the database context, unless the list is being read.</summary>
    /// <param name="action">What to do.</param>
    /// <param name="covers">It changes something, so the page is covered meanwhile.</param>
    /// <returns>False when nothing was done.</returns>
    protected async Task<bool> TryUseDatabaseAsync(Func<Task> action, bool covers = false)
    {
        if (_isLoading)
        {
            return false;
        }

        using var progress = Progress.Start(covers);
        _isLoading = true;
        try
        {
            await action();
        }
        finally
        {
            _isLoading = false;
        }

        // The address changed meanwhile.
        if (_isStale)
        {
            await ReloadAsync();
        }

        return true;
    }

    protected abstract Task<Result> LoadAsync();

    /// <summary>Changes the address; a value of null leaves it out.</summary>
    protected void Show(IReadOnlyDictionary<string, object?> query) =>
        Navigation.NavigateTo(Navigation.GetUriWithQueryParameters(query), replace: true);

    protected static string? NullIfEmpty(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
}
