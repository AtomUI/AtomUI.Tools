using AtomUI.Tools.Agent.Docs.Input;
using AtomUI.Tools.Agent.Extraction;
using Microsoft.Extensions.FileSystemGlobbing;

namespace AtomUI.Tools.Agent.Docs.Extract;

internal static class ThemeFileSelection
{
    public static IReadOnlyList<ThemeSource> Read(string root, ProductConfig product, IReadOnlyList<LoadedProject> projects)
    {
        var directories = projects.Where(project => product.Assemblies.Contains(project.Compilation.AssemblyName, StringComparer.OrdinalIgnoreCase))
            .Select(project => Path.GetDirectoryName(project.Path)!).Distinct(StringComparer.Ordinal).ToArray();
        var paths = product.ThemeFiles is { } globs
            ? Match(root, globs)
            : directories.SelectMany(directory => Match(directory, ["**/Themes/**/*.axaml"]));

        return paths.Where(path => Path.GetExtension(path).Equals(".axaml", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFullPath).Distinct(StringComparer.Ordinal)
            .Select(path => (Relative: Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/'), Path: path))
            .Where(file => file.Relative != ".." && !file.Relative.StartsWith("../", StringComparison.Ordinal))
            .OrderBy(file => file.Relative, StringComparer.Ordinal)
            .Select(file => new ThemeSource(file.Relative, File.ReadAllText(file.Path))).ToArray();
    }

    private static IEnumerable<string> Match(string directory, IReadOnlyList<string> globs)
    {
        if (globs.Count == 0)
        {
            return [];
        }

        var matcher = new Matcher(StringComparison.Ordinal);
        foreach (var glob in globs)
        {
            matcher.AddInclude(glob);
        }

        return matcher.GetResultsInFullPath(directory);
    }
}
