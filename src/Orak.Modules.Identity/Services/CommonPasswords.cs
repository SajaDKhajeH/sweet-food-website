using System.Collections.Frozen;

namespace Orak.Modules.Identity.Services;

/// <summary>The bundled deny-list of common passwords; see common-passwords.NOTICE.txt for its source.</summary>
internal static class CommonPasswords
{
    private const string ResourceName = "Orak.Modules.Identity.common-passwords.txt";

    private static readonly Lazy<FrozenSet<string>> Entries = new(Load);

    public static int Count => Entries.Value.Count;

    public static bool Contains(string password) => Entries.Value.Contains(password);

    private static FrozenSet<string> Load()
    {
        using var stream = typeof(CommonPasswords).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is missing.");
        using var reader = new StreamReader(stream);

        var passwords = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length > 0)
            {
                passwords.Add(line);
            }
        }

        return passwords.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    }
}
