namespace Orak.Web.Public;

/// <summary>What stands above every page of an account.</summary>
/// <param name="Title">Of the page.</param>
/// <param name="Mobile">Who is signed in.</param>
/// <param name="IsOrders">Whether the page belongs to the orders or to the addresses.</param>
internal sealed record AccountHead(string Title, string Mobile, bool IsOrders);
