using System.Text.RegularExpressions;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Security;

namespace Orak.ArchitectureTests;

/// <summary>The table in SECURITY.md §3 and <see cref="Permissions"/> are the same matrix.</summary>
[Trait("Feature", "F-IDN-06")]
public sealed partial class PermissionMatrixTests
{
    private const string Allowed = "✔";
    private const string Refused = "–";

    private const string PagesRow = "| Pages: delete | `DeletePages` | – | ✔ | – |";

    private static readonly string[] RoleNames = [Roles.SuperAdmin, Roles.TenantOwner, Roles.TenantEditor];

    private static readonly string Document =
        File.ReadAllText(Path.Combine(RepositoryFiles.Root, "docs", "02-architecture", "SECURITY.md"))
            .ReplaceLineEndings("\n");

    [Fact]
    public void Table_EqualsThePermissionsInCode() => Differences(Document).ShouldBeEmpty();

    // Deliberate mismatches: the comparison must be able to fail, whichever side is wrong.
    [Theory]
    [InlineData("| Pages: delete | `DeletePages` | – | ✔ | ✔ |", "DeletePages, TenantEditor: document allows, code refuses")]
    [InlineData("| Pages: delete | `DeletePages` | – | – | – |", "DeletePages, TenantOwner: document refuses, code allows")]
    [InlineData("| Pages: delete | `DeletePages` | ✔ | ✔ | – |", "DeletePages, SuperAdmin: document allows, code refuses")]
    [InlineData("| Pages: delete | `DeletePages` | – | ✔ | maybe |", "DeletePages, TenantEditor: unreadable cell 'maybe'")]
    [InlineData("| Pages: delete | `DeletePages` | – | ✔ |  |", "DeletePages, TenantEditor: unreadable cell ''")]
    [InlineData(PagesRow + "\n" + PagesRow, "DeletePages: 2 rows")]
    [InlineData(PagesRow + "\n| Other | `EditOther` | – | ✔ | – |", "EditOther: not in code")]
    [InlineData(PagesRow + "\n| Other | `1` | – | ✔ | – |", "1: not in code")]
    [InlineData("", "DeletePages: 0 rows")]
    public void Table_DeliberateMismatch_IsReported(string row, string difference)
    {
        // An empty line would end the table, so a missing row takes its line break along.
        var changed = row.Length == 0
            ? Document.Replace(PagesRow + "\n", string.Empty, StringComparison.Ordinal)
            : Document.Replace(PagesRow, row, StringComparison.Ordinal);
        changed.ShouldNotBe(Document);

        Differences(changed).ShouldBe([difference]);
    }

    [Fact]
    public void Table_MissingOrEmpty_Fails()
    {
        var lines = Document.Split('\n');
        var withoutTable = string.Join('\n', lines.Where(l => !l.StartsWith('|')));
        var withoutRows = string.Join('\n', lines.Where(l => !l.StartsWith('|') || !l.Contains(" `", StringComparison.Ordinal)
            || l.Contains("`Permission`", StringComparison.Ordinal)));
        var withoutSection = Document.Replace("## 3. Authorization", "## Authorization", StringComparison.Ordinal);

        Should.Throw<InvalidOperationException>(() => Differences(withoutTable)).Message.ShouldContain("no table");
        Should.Throw<InvalidOperationException>(() => Differences(withoutRows)).Message.ShouldContain("no rows");
        Should.Throw<InvalidOperationException>(() => Differences(withoutSection)).Message.ShouldContain("no section");
    }

    [Fact]
    public void Table_WithoutARoleColumn_Fails()
    {
        var changed = Document.Replace("| TenantEditor |", "| Editor |", StringComparison.Ordinal);

        Should.Throw<InvalidOperationException>(() => Differences(changed)).Message.ShouldContain("columns");
    }

    private static List<string> Differences(string document)
    {
        var differences = new List<string>();
        var rows = Rows(document).ToLookup(r => r.Permission, r => r.Cells);

        differences.AddRange(rows.Select(r => r.Key).Except(Enum.GetNames<Permission>()).Select(p => $"{p}: not in code"));
        foreach (var permission in Enum.GetValues<Permission>())
        {
            var matching = rows[permission.ToString()].ToList();
            if (matching.Count != 1)
            {
                differences.Add($"{permission}: {matching.Count} rows");
                continue;
            }

            foreach (var role in RoleNames)
            {
                var cell = matching[0][role];
                var inCode = Permissions.RolesFor(permission).Contains(role);
                if (cell is not (Allowed or Refused))
                {
                    differences.Add($"{permission}, {role}: unreadable cell '{cell}'");
                }
                else if ((cell == Allowed) != inCode)
                {
                    differences.Add(inCode
                        ? $"{permission}, {role}: document refuses, code allows"
                        : $"{permission}, {role}: document allows, code refuses");
                }
            }
        }

        return differences;
    }

    private static List<(string Permission, Dictionary<string, string> Cells)> Rows(string document)
    {
        var section = Section().Match(document);
        if (!section.Success)
        {
            throw new InvalidOperationException("SECURITY.md has no section 3.");
        }

        var table = section.Value.Split('\n').Where(l => l.StartsWith('|')).Select(Cells).ToList();
        if (table.Count == 0)
        {
            throw new InvalidOperationException("SECURITY.md §3 has no table.");
        }

        var header = table[0];
        if (!header.SequenceEqual(["Capability", "`Permission`", .. RoleNames]))
        {
            throw new InvalidOperationException($"SECURITY.md §3 has other columns: {string.Join(", ", header)}");
        }

        // The second line is the separator.
        if (table.Count < 3)
        {
            throw new InvalidOperationException("SECURITY.md §3 has no rows.");
        }

        return
        [
            .. table.Skip(2).Select(cells =>
            {
                cells.Length.ShouldBe(header.Length, string.Join(" | ", cells));
                return (cells[1].Trim('`'), RoleNames.ToDictionary(r => r, r => cells[Array.IndexOf(header, r)]));
            }),
        ];
    }

    private static string[] Cells(string line) => [.. line.Trim().Trim('|').Split('|').Select(c => c.Trim())];

    [GeneratedRegex(@"^## 3\. .*?(?=^## |\z)", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex Section();
}
