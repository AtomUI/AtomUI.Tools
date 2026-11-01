using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

internal static class GeneratorHarness
{
    public const string FixtureAssemblyName = "FixtureLib";
    public const string ManifestHintName = "AtomUIAgentKnowledge.g.cs";

    private static readonly Lazy<ImmutableArray<MetadataReference>> References = new Lazy<ImmutableArray<MetadataReference>>(BuildReferences);

    public static GeneratorRunResult Run(
        IIncrementalGenerator generator,
        IEnumerable<(string Path, string Source)> sources,
        IDictionary<string, string> globalOptions,
        IEnumerable<AdditionalText>? additionalFiles = null,
        IDictionary<string, IDictionary<string, string>>? additionalFileOptions = null,
        IEnumerable<MetadataReference>? references = null)
    {
        var compilation = CreateCompilation(sources, references: references);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { generator.AsSourceGenerator() },
            additionalFiles ?? Array.Empty<AdditionalText>(),
            (CSharpParseOptions)compilation.SyntaxTrees.First().Options,
            new TestAnalyzerConfigOptionsProvider(globalOptions, additionalFileOptions));
        driver = driver.RunGenerators(compilation);
        return driver.GetRunResult().Results.Single();
    }

    /// <param name="assemblyName">The assembly name; <see cref="FixtureAssemblyName"/> by default.</param>
    /// <param name="references">Extra references (e.g. another fixture compilation) besides the BCL, Avalonia and annotations.</param>
    public static CSharpCompilation CreateCompilation(
        IEnumerable<(string Path, string Source)> sources,
        string? assemblyName = null,
        IEnumerable<MetadataReference>? references = null)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Parse);
        var trees = sources.Select(s => CSharpSyntaxTree.ParseText(s.Source, parseOptions, s.Path)).ToList();
        if (trees.Count == 0)
        {
            trees.Add(CSharpSyntaxTree.ParseText("", parseOptions, "Empty.cs"));
        }

        return CSharpCompilation.Create(
            assemblyName ?? FixtureAssemblyName,
            trees,
            references is null ? References.Value : References.Value.AddRange(references),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    public static KnowledgeDocument? ReadKnowledge(GeneratorRunResult result)
    {
        var source = result.GeneratedSources.FirstOrDefault(s => s.HintName == ManifestHintName);
        if (source.SourceText is null)
        {
            return null;
        }

        var text = source.SourceText.ToString();
        const string Start = "public const string Json = @\"";
        var begin = text.IndexOf(Start, StringComparison.Ordinal);
        if (begin < 0)
        {
            return null;
        }

        begin += Start.Length;
        var end = text.LastIndexOf("\";", StringComparison.Ordinal);
        var json = text.Substring(begin, end - begin).Replace("\"\"", "\"");
        return KnowledgeJsonReader.Read(json);
    }

    private static ImmutableArray<MetadataReference> BuildReferences()
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tpa = (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "";
        foreach (var path in tpa.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            paths.Add(path);
        }

        AddWithAvaloniaReferences(typeof(Avalonia.Controls.Button).Assembly, paths);
        paths.Add(typeof(LLMsExportAttribute).Assembly.Location);

        return paths.Where(File.Exists)
                    .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
                    .ToImmutableArray();
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Test harness loads Avalonia references from the test output.")]
    private static void AddWithAvaloniaReferences(System.Reflection.Assembly root, HashSet<string> paths)
    {
        var pending = new Queue<System.Reflection.Assembly>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        pending.Enqueue(root);
        while (pending.Count > 0)
        {
            var assembly = pending.Dequeue();
            if (!seen.Add(assembly.GetName().Name ?? ""))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(assembly.Location))
            {
                paths.Add(assembly.Location);
            }

            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name is null || !reference.Name.StartsWith("Avalonia", StringComparison.Ordinal))
                {
                    continue;
                }

                try
                {
                    pending.Enqueue(System.Reflection.Assembly.Load(reference));
                }
                catch (FileNotFoundException)
                {
                }
            }
        }
    }

    internal sealed class TestAnalyzerConfigOptionsProvider : AnalyzerConfigOptionsProvider
    {
        private static readonly AnalyzerConfigOptions Empty = new TestAnalyzerConfigOptions(new Dictionary<string, string>());

        private readonly Dictionary<string, AnalyzerConfigOptions> _fileOptions = new Dictionary<string, AnalyzerConfigOptions>(StringComparer.Ordinal);

        /// <param name="fileOptions">Per additional file (keyed by <see cref="AdditionalText.Path"/>) analyzer config metadata,
        /// e.g. <c>build_metadata.AdditionalFiles.AtomUIAgentKnowledgeKind</c>.</param>
        public TestAnalyzerConfigOptionsProvider(IDictionary<string, string> globalOptions, IDictionary<string, IDictionary<string, string>>? fileOptions)
        {
            GlobalOptions = new TestAnalyzerConfigOptions(globalOptions);
            if (fileOptions is not null)
            {
                foreach (var entry in fileOptions)
                {
                    _fileOptions[entry.Key] = new TestAnalyzerConfigOptions(entry.Value);
                }
            }
        }

        public override AnalyzerConfigOptions GlobalOptions { get; }

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Empty;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
            => _fileOptions.TryGetValue(textFile.Path, out var options) ? options : Empty;
    }

    private sealed class TestAnalyzerConfigOptions : AnalyzerConfigOptions
    {
        private readonly Dictionary<string, string> _values;

        public TestAnalyzerConfigOptions(IDictionary<string, string> values)
        {
            _values = new Dictionary<string, string>(values, KeyComparer);
        }

        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
            => _values.TryGetValue(key, out value);
    }
}

/// <summary>In-memory additional file for generator tests.</summary>
internal sealed class InMemoryAdditionalText : AdditionalText
{
    private readonly SourceText _text;

    public InMemoryAdditionalText(string path, string text)
    {
        Path = path;
        _text = SourceText.From(text);
    }

    public override string Path { get; }

    public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
}
