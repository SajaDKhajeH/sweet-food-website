using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Orak.Web.Public;

/// <summary>How the head of a page of a studio looks.</summary>
internal enum StudioHeader
{
    Normal,

    /// <summary>Lies on the picture that begins the page.</summary>
    OnPicture,

    /// <summary>Only the name: a customer who watches films is not led away.</summary>
    NameOnly,
}

internal static class StudioHeaderExtensions
{
    public static void Use(this ViewDataDictionary viewData, StudioHeader header) => viewData[nameof(StudioHeader)] = header;

    public static StudioHeader Header(this ViewDataDictionary viewData) => viewData[nameof(StudioHeader)] as StudioHeader? ?? StudioHeader.Normal;
}
