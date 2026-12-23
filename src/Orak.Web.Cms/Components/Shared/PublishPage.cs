using Orak.SharedKernel.Publishing;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>The page of something that visitors see once it is published.</summary>
/// <typeparam name="TInput">The form as its service gives and takes it.</typeparam>
public abstract class PublishPage<TInput> : EditPage<TInput>
    where TInput : class, new()
{
    /// <summary>Of <see cref="EditPage{TInput}.Input"/>. It changes only when the form is sent, so it is the stored one.</summary>
    protected abstract PublishStatus Status { get; set; }

    /// <summary>On the site, with the slug.</summary>
    protected abstract string PathOf(TInput input);

    protected override void TellSaved(TInput input) => SavedNotice.Show(Snackbar, L, Status, PathOf(input));

    protected async Task SaveAsAsync(PublishStatus status)
    {
        var before = Status;
        Status = status;
        if (!await SaveAsync())
        {
            Status = before;
        }
    }
}
