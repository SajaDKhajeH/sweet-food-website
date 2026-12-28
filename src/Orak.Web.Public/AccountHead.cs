namespace Orak.Web.Public;

/// <summary>What stands above every page of an account.</summary>
/// <param name="Title">Of the page.</param>
/// <param name="Mobile">Who is signed in.</param>
/// <param name="Part">What the page belongs to.</param>
internal sealed record AccountHead(string Title, string Mobile, AccountPart Part);
