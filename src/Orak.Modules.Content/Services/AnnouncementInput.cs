namespace Orak.Modules.Content.Services;

/// <summary>The form of the line above every page of the site, as typed.</summary>
public sealed class AnnouncementInput
{
    public const int TextMaxLength = 200;
    public const int LinkMaxLength = 500;

    /// <summary>Empty for no announcement.</summary>
    public string? Text { get; set; }

    /// <summary>A path of the site such as <c>/products</c>, or an https address.</summary>
    public string? Link { get; set; }

    /// <summary>The last day it is shown, in the Jalali calendar; empty when it stays.</summary>
    public string? LastDay { get; set; }

    /// <summary>The state this form was filled from; null if nothing was stored yet.</summary>
    public byte[]? Version { get; init; }
}
