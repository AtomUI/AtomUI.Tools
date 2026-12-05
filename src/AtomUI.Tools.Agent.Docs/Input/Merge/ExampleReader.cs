using System.Text.RegularExpressions;
using System.Xml.Linq;
using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal static class ExampleReader
{
    public static List<BundleExample> Read(ProductConfig config, string repository, IReadOnlyList<string> languages,
        HashSet<string> required, bool complete)
    {
        var result = new List<BundleExample>();
        if (required.Count == 0)
            return result;
        if (config.Samples is null)
            throw new InvalidDataException($"Product '{config.Id}' references examples but does not declare a samples directory.");

        var root = Path.GetFullPath(config.Samples, repository);
        if (!Directory.Exists(root))
            throw new InvalidDataException($"Missing samples directory '{root}'.");
        var examples = new Dictionary<string, BundleExample>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(root, "*.axaml", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var content = NarrativeMerge.Read(path);
            var document = XDocument.Parse(content, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
            var markers = (document.Root?.Nodes().OfType<XComment>() ?? [])
                .Concat(document.Nodes().OfType<XComment>()).Where(c => c.Value.TrimStart().StartsWith("example:", StringComparison.Ordinal)).ToArray();
            if (markers.Length == 0)
                continue;
            if (markers.Length != 1 || document.Root?.Name.LocalName != "UserControl")
                throw new InvalidDataException($"'{path}': an example requires one marker on a UserControl.");

            var marker = markers[0];
            var fields = marker.Value.Trim()[8..].Split('|', StringSplitOptions.TrimEntries);
            var id = fields[0];
            if (!Regex.IsMatch(id, @"^[a-z0-9]+(?:-[a-z0-9]+)*$") || fields.Length > languages.Count + 1 ||
                fields.Skip(1).Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"'{path}': invalid example ID or titles in its marker.");

            var example = new BundleExample { Id = id };
            if (!examples.TryAdd(id, example))
                throw new InvalidDataException($"'{path}': duplicate example '{id}'.");
            if (!required.Contains(id))
                continue;

            if (fields.Length < 2 || (complete && fields.Length != languages.Count + 1))
                throw new InvalidDataException($"'{path}': incomplete titles for '{id}'.");
            for (var i = 1; i < fields.Length; i++)
                example.Titles.Set(languages[i - 1], fields[i]);
            var markerText = "<!--" + marker.Value + "-->";
            var markerStart = content.IndexOf(markerText, StringComparison.Ordinal);
            content = content.Remove(markerStart, markerText.Length);
            example.Files.Add(File(path, "axaml", content));
            if (System.IO.File.Exists(path + ".cs"))
                example.Files.Add(File(path + ".cs", "csharp"));
            Validate(example, path, complete);
        }

        if (required.Contains("setup-program") && System.IO.File.Exists(Path.Combine(root, "Program.cs")))
        {
            var path = Path.Combine(root, "Program.cs");
            var setup = new BundleExample { Id = "setup-program", Files = [File(path, "csharp")] };
            foreach (var language in languages)
                setup.Titles.Set(language, language == "cn" ? "最小启动程序" : "Minimal startup program");
            if (!examples.TryAdd(setup.Id, setup))
                throw new InvalidDataException($"'{path}': duplicate example '{setup.Id}'.");
            Validate(setup, path, complete);
        }

        foreach (var id in required.Order(StringComparer.Ordinal))
        {
            if (!examples.TryGetValue(id, out var example))
                throw new InvalidDataException($"Missing referenced example '{id}' in '{root}'.");
            result.Add(example);
        }
        if (complete)
        {
            foreach (var file in Directory.EnumerateFiles(root, "*.csproj", SearchOption.TopDirectoryOnly))
            {
                var project = XDocument.Load(file);
                if (project.Descendants().Any(e => e.Name.LocalName == "ProjectReference"))
                    throw new InvalidDataException($"'{file}': sample projects must use public NuGet package references.");
            }
        }
        return result;

        BundleExampleFile File(string path, string language, string? content = null) => new()
        {
            Path = NarrativeMerge.Relative(root, path), Language = language, Content = content ?? NarrativeMerge.Read(path)
        };
    }

    private static void Validate(BundleExample example, string path, bool complete)
    {
        if (!complete)
            return;
        if (example.Files.Sum(f => f.Content.TrimEnd('\n').Count(c => c == '\n') + 1) > 60 ||
            example.Files.Any(f => Regex.IsMatch(f.Content, @"\bgallery:|\b(?:ReactiveUI|HttpClient|WebClient)\b", RegexOptions.IgnoreCase)))
            throw new InvalidDataException($"'{path}': example '{example.Id}' exceeds 60 lines or includes a forbidden dependency.");
    }
}
