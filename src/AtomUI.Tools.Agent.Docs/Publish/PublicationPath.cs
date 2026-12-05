using System.Text.RegularExpressions;

namespace AtomUI.Tools.Agent.Docs.Publish;

internal static partial class PublicationPath
{
    public static void RequireRelative(string path)
    {
        if (path.Length == 0 || path.Contains('\\') || path.Contains(':') || path.Contains('%') || path.Contains('#') ||
            path.Split('/').Any(segment => segment is "" or "." or ".." || segment.Any(char.IsControl)))
            throw new InvalidDataException($"Unsafe library path '{path}'.");
    }

    public static void RequireId(string id)
    {
        if (!ProductId().IsMatch(id))
            throw new InvalidDataException($"Invalid product '{id}'.");
    }

    public static bool VersionFile(string relative)
    {
        if (relative.StartsWith("controls/", StringComparison.Ordinal) ||
            relative.StartsWith("services/", StringComparison.Ordinal) || relative.StartsWith("guides/", StringComparison.Ordinal))
            return true;
        return relative is "manifest.json" or "bundle.json" || !relative.Contains('/') &&
            (relative.StartsWith("llms", StringComparison.Ordinal) && relative.EndsWith(".txt", StringComparison.Ordinal) ||
             relative.StartsWith("llms-", StringComparison.Ordinal) && relative.EndsWith(".md", StringComparison.Ordinal) ||
             (relative.StartsWith("api-", StringComparison.Ordinal) || relative.StartsWith("tokens-", StringComparison.Ordinal)) &&
             relative.EndsWith(".md", StringComparison.Ordinal));
    }

    public static string PhysicalDirectory(string path)
    {
        var entry = new DirectoryInfo(Path.GetFullPath(path));
        if (entry.Parent is null)
            return entry.FullName;
        var child = new DirectoryInfo(Path.Combine(PhysicalDirectory(entry.Parent.FullName), entry.Name));
        return child.LinkTarget is null ? child.FullName : child.ResolveLinkTarget(returnFinalTarget: true)!.FullName;
    }

    public static string CheckedPath(string root, string relative)
    {
        RequireRelative(relative);
        var path = root;
        foreach (var name in relative.Split('/'))
        {
            path = Path.Combine(path, name);
            if (new FileInfo(path).LinkTarget is not null)
                throw new InvalidDataException($"Library path '{relative}' traverses a symbolic link.");
        }
        return path;
    }

    public static bool Contains(string root, string path)
    {
        var rel = Path.GetRelativePath(root, path);
        return rel != ".." && !rel.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathRooted(rel);
    }

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProductId();
}
