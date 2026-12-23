namespace Orak.Web.Public;

/// <summary>What the list of addresses says after a form.</summary>
public enum AddressNotice
{
    None,
    Saved,
    Deleted,

    /// <summary>The next purchase goes there.</summary>
    Chosen,
}
