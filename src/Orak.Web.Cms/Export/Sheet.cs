namespace Orak.Web.Cms.Export;

/// <summary>A sheet of an Excel file.</summary>
/// <param name="Name">On its tab.</param>
/// <param name="Columns">The first row.</param>
/// <param name="Rows">
/// The others. An <see cref="int"/> or a <see cref="decimal"/> becomes a number to calculate with, and everything else is
/// text; null leaves the cell empty.
/// </param>
internal sealed record Sheet(string Name, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows);
