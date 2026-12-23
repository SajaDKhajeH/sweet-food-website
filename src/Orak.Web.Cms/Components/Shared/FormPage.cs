using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using Orak.SharedKernel.Results;
using Orak.Web.Cms.Components.Layout;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>A page with one <see cref="CmsForm"/>. Everything on it shares one database context: one thing at a time.</summary>
public abstract class FormPage : ComponentBase
{
    [Inject]
    protected IStringLocalizer<SharedResource> L { get; set; } = null!;

    [Inject]
    protected NavigationManager Navigation { get; set; } = null!;

    [Inject]
    protected IDialogService Dialogs { get; set; } = null!;

    [Inject]
    protected ISnackbar Snackbar { get; set; } = null!;

    [Inject]
    protected ListAddresses Lists { get; set; } = null!;

    [Inject]
    private PageProgress Progress { get; set; } = null!;

    /// <summary>For the form to be told that it was saved.</summary>
    protected CmsForm? Form { get; set; }

    protected FormErrors Errors { get; private set; } = null!;

    protected string? LoadError { get; set; }

    protected bool IsSaving { get; private set; }

    protected bool IsUploading { get; set; }

    protected bool IsBusy => IsSaving || IsUploading;

    protected override void OnInitialized() => Errors = new FormErrors(L);

    /// <summary>Runs what the user asked for with a button, and shows what is wrong. A second press is ignored.</summary>
    /// <param name="action">Finished even if the page is closed meanwhile, so without a cancellation token.</param>
    /// <returns>Whether it was done.</returns>
    protected async Task<bool> RunAsync(Func<Task<Result>> action)
    {
        if (IsBusy)
        {
            return false;
        }

        using var progress = Progress.Start(covers: true);
        IsSaving = true;
        Errors.Clear();
        try
        {
            var result = await action();
            if (!result.IsSuccess)
            {
                Errors.Show(result.Error!, FieldOf);
            }

            return result.IsSuccess;
        }
        finally
        {
            IsSaving = false;
        }
    }

    /// <summary>The field an error is about.</summary>
    protected virtual string? FieldOf(Error error) => error.Details?.GetValueOrDefault("field");

    /// <summary>Goes back to the list after the thing was saved or deleted, as the list was left.</summary>
    protected void Leave(string list)
    {
        Form?.Release();
        Navigation.NavigateTo(Lists.Of(list));
    }
}
