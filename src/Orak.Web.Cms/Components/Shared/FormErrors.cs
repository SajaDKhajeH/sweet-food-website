using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Results;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>What is wrong with a form: shown at each field, and all together above the form.</summary>
public sealed class FormErrors(IStringLocalizer<SharedResource> localizer)
{
    // How the services name the field in the details of an error.
    private const string FieldKey = "field";

    private readonly Dictionary<string, string> _labels = new(StringComparer.Ordinal);
    private List<FormError> _errors = [];

    public IReadOnlyList<FormError> All => _errors;

    /// <summary>Whether the user has yet to be taken to the first one.</summary>
    public bool IsNew { get; set; }

    /// <summary>What a field is called above the form.</summary>
    public void Name(string field, string label) => _labels[field] = label;

    public string? LabelOf(FormError error) => error.Field is null ? null : _labels.GetValueOrDefault(error.Field);

    public string? Of(string field) => _errors.Find(e => e.Field == field)?.Text;

    public bool Has(string field) => _errors.Exists(e => e.Field == field);

    public void Clear() => _errors = [];

    /// <summary>The field was changed; whether that was enough shows the next time the form is sent.</summary>
    public void Clear(string field) => _errors.RemoveAll(e => e.Field == field);

    /// <summary>Those of the fields whose name begins with this.</summary>
    public void ClearAll(string prefix) => _errors.RemoveAll(e => e.Field?.StartsWith(prefix, StringComparison.Ordinal) == true);

    /// <summary>Shows everything that a service complained about.</summary>
    /// <param name="error">Of the service.</param>
    /// <param name="fieldOf">For a service that names the field by the code of the error.</param>
    public void Show(Error error, Func<Error, string?>? fieldOf = null)
    {
        fieldOf ??= e => e.Details?.GetValueOrDefault(FieldKey);
        _errors = [.. error.Others.Prepend(error).Select(e => new FormError(fieldOf(e), localizer[e.MessageKey]))];
        IsNew = true;
    }

    /// <summary>Something that shows while a field is filled in, so the user is not taken anywhere.</summary>
    public void Set(string field, string text)
    {
        Clear(field);
        _errors.Add(new FormError(field, text));
    }
}

/// <param name="Field">Null when it concerns the whole form.</param>
/// <param name="Text">For the user.</param>
public sealed record FormError(string? Field, string Text);
