using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MudBlazor;
using Orak.Modules.Content.Services;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>
/// Formatted text (CMS-UX.md §5). The text stays in the browser until the form asks for it with
/// <see cref="ReadAsync"/>, so that typing causes no traffic and saving cannot miss the last words.
/// </summary>
public sealed partial class RichTextEditor(IJSRuntime js) : IAsyncDisposable
{
    private ElementReference _root;
    private IJSObjectReference? _module;
    private IJSObjectReference? _editor;

    /// <summary>The text to start with. A later change is ignored: give the component another key to start over.</summary>
    [Parameter]
    public string? InitialHtml { get; set; }

    [Parameter, EditorRequired]
    public string Label { get; set; } = string.Empty;

    /// <summary>The property of the form, as a service names it.</summary>
    [Parameter, EditorRequired]
    public string Field { get; set; } = string.Empty;

    /// <summary>A button of the toolbar was used. Typing the browser reports by itself.</summary>
    [Parameter]
    public EventCallback ToolUsed { get; set; }

    [CascadingParameter]
    private FormErrors? Errors { get; set; }

    private string? ErrorText => Errors?.Of(Field);

    /// <summary>
    /// What is in the editor now, for a service that sanitizes it. A text over <see cref="RichText.MaxLength"/>
    /// arrives one character too long, for the service to refuse.
    /// </summary>
    public async Task<string?> ReadAsync(CancellationToken ct = default)
    {
        if (_editor is null)
        {
            return InitialHtml;
        }

        await using var reference = await _editor.InvokeAsync<IJSStreamReference>("read", ct, RichText.MaxLength);
        await using var stream = await reference.OpenReadStreamAsync(4L * (RichText.MaxLength + 1), ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_editor is not null)
            {
                await _editor.InvokeVoidAsync("destroy");
                await _editor.DisposeAsync();
            }

            if (_module is not null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The page is gone, and the editor with it.
        }
    }

    protected override void OnParametersSet() => Errors?.Name(Field, Label);

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            _module = await js.InvokeAsync<IJSObjectReference>("import", $"./{Assets["js/rich-text-editor.js"]}");
            _editor = await _module.InvokeAsync<IJSObjectReference>("create", _root, InitialHtml ?? string.Empty, Label);
        }
    }

    private async Task InsertImageAsync()
    {
        if (_editor is null
            || await MediaPicker.OpenAsync(Dialogs, L["Cms.RichText.Image"], requireAltText: true) is not [var image])
        {
            return;
        }

        // The numbers only tell the browser the proportions before the image has arrived.
        await _editor.InvokeVoidAsync(
            "insertImage", MediaEndpoint.AddressOf(image.Id, "md"), image.AltText, image.Width, image.Height);
    }

    private (string Command, string Name, string Icon)[] Commands() =>
    [
        ("h2", L["Cms.RichText.Heading"], Icons.Material.Filled.Title),
        ("h3", L["Cms.RichText.Subheading"], Icons.Material.Filled.TextFields),
        ("bold", L["Cms.RichText.Bold"], Icons.Material.Filled.FormatBold),
        ("italic", L["Cms.RichText.Italic"], Icons.Material.Filled.FormatItalic),
        ("underline", L["Cms.RichText.Underline"], Icons.Material.Filled.FormatUnderlined),
        ("bulletList", L["Cms.RichText.BulletList"], Icons.Material.Filled.FormatListBulleted),
        ("orderedList", L["Cms.RichText.NumberedList"], Icons.Material.Filled.FormatListNumbered),
        ("blockquote", L["Cms.RichText.Quote"], Icons.Material.Filled.FormatQuote),
        ("clear", L["Cms.RichText.Clear"], Icons.Material.Filled.FormatClear),
    ];
}
