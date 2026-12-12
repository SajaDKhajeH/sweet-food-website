namespace Orak.ArchitectureTests;

[Trait("Feature", "F-FND-05")]
public sealed class SourceRuleTests
{
    [Fact]
    public void Sources_AreFound() => RepositoryFiles.Sources.Count.ShouldBeGreaterThan(40);

    [Fact]
    public void IgnoreQueryFilters_OnlyOnAllowList() =>
        SourceRules.QueryFilterBypass(RepositoryFiles.Sources).ShouldBeEmpty();

    [Fact]
    public void Clock_IsReadThroughTimeProvider() =>
        SourceRules.DirectClockAccess(RepositoryFiles.Sources).ShouldBeEmpty();

    [Fact]
    public void RawMarkup_OnlyInSafeHtml() => SourceRules.UnencodedMarkup(RepositoryFiles.Sources).ShouldBeEmpty();

    [Fact]
    public void RawSql_IsNotUsed() => SourceRules.RawSql(RepositoryFiles.Sources).ShouldBeEmpty();

    [Fact]
    public void BulkUpdates_NeverSetTenantId() =>
        SourceRules.BulkTenantReassignment(RepositoryFiles.Sources).ShouldBeEmpty();

    [Fact]
    public void Code_HasNoPersianLiterals() => SourceRules.PersianLiterals(RepositoryFiles.Sources).ShouldBeEmpty();

    [Fact]
    public void Css_UsesLogicalProperties() =>
        SourceRules.PhysicalCssProperties(RepositoryFiles.Sources).ShouldBeEmpty();

    // Deliberate violations: every rule must be able to fail.
    public static TheoryData<string, string, string> Violations => new()
    {
        { nameof(SourceRules.QueryFilterBypass), "src/X/ProductService.cs", "q.IgnoreQueryFilters()" },
        { nameof(SourceRules.DirectClockAccess), "src/X/A.cs", "var now = DateTime.UtcNow;" },
        { nameof(SourceRules.DirectClockAccess), "src/X/B.cs", "var now = DateTimeOffset.Now;" },
        { nameof(SourceRules.UnencodedMarkup), "src/X/C.cshtml", "@Html.Raw(Model.Text)" },
        { nameof(SourceRules.UnencodedMarkup), "src/X/D.razor", "@((MarkupString)text)" },
        { nameof(SourceRules.RawSql), "src/X/E.cs", "db.Database.ExecuteSqlRawAsync(sql)" },
        { nameof(SourceRules.BulkTenantReassignment), "src/X/F.cs", "s.SetProperty(x => x.TenantId, other)" },
        { nameof(SourceRules.PersianLiterals), "src/X/G.razor", "<p>سلام</p>" },
        { nameof(SourceRules.PhysicalCssProperties), "src/X/a.css", ".a { margin-left: 1rem; }" },
        { nameof(SourceRules.PhysicalCssProperties), "src/X/b.css", ".a { text-align: right; }" },
    };

    [Theory]
    [MemberData(nameof(Violations))]
    public void Rule_DeliberateViolation_IsReported(string rule, string path, string content)
    {
        var method = typeof(SourceRules).GetMethod(rule)!;

        var offenders = (IEnumerable<string>)method.Invoke(null, [new[] { new SourceFile(path, content) }])!;

        offenders.ShouldBe([path]);
    }
}
