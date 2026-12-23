using Microsoft.AspNetCore.Components;

namespace Orak.Web.Cms.Components.Shared;

/// <summary>
/// The address each list was last seen at, with its filter and page, so that the way back from an item leads to the
/// same place. One per circuit.
/// </summary>
public sealed class ListAddresses(NavigationManager navigation)
{
    private readonly Dictionary<string, string> _addresses = new(StringComparer.Ordinal);

    /// <param name="list">The path of the list, which is being shown.</param>
    public void Remember(string list) => _addresses[list] = "/" + navigation.ToBaseRelativePath(navigation.Uri);

    public string Of(string list) => _addresses.GetValueOrDefault(list, list);
}
