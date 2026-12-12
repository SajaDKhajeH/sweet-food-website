namespace Orak.ArchitectureTests;

/// <summary>A source file as the rules see it; fixtures build these from inline text.</summary>
public sealed record SourceFile(string Path, string Content)
{
    public string Name => System.IO.Path.GetFileName(Path);
}

internal static class RepositoryFiles
{
    private static readonly string[] Extensions = [".cs", ".razor", ".cshtml", ".js", ".css"];

    public static string Root { get; } = FindRoot();

    /// <summary>Hand-written sources under src/.</summary>
    public static IReadOnlyList<SourceFile> Sources { get; } =
    [
        .. Directory.EnumerateFiles(System.IO.Path.Combine(Root, "src"), "*", SearchOption.AllDirectories)
            .Where(f => Extensions.Contains(System.IO.Path.GetExtension(f)))
            .Select(f => System.IO.Path.GetRelativePath(Root, f).Replace('\\', '/'))
            .Where(f => !f.Contains("/bin/", StringComparison.Ordinal)
                && !f.Contains("/obj/", StringComparison.Ordinal)
                && !f.Contains("/Migrations/", StringComparison.Ordinal))
            .Select(f => new SourceFile(f, File.ReadAllText(System.IO.Path.Combine(Root, f)))),
    ];

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(System.IO.Path.Combine(directory.FullName, "OrakWebPlatform.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Solution root not found.");
    }
}
