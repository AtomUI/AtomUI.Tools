using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace AtomUI.Tools.Agent.Extraction.Tests;

internal static class ExtractionHarness
{
    public const string FixtureAssemblyName = "FixtureLib";

    private static readonly Lazy<ImmutableArray<MetadataReference>> References = new Lazy<ImmutableArray<MetadataReference>>(BuildReferences);

    public static KnowledgeDocument Run(IEnumerable<(string Path, string Source)> sources,
        KnowledgeOptions? options = null, IReadOnlyList<AdditionalText>? referenceDocs = null,
        IEnumerable<MetadataReference>? references = null, IEnumerable<IKnowledgeContributor>? plugins = null)
        => KnowledgeExtractor.Extract(new KnowledgeContext(CreateCompilation(sources, references: references), options ?? new(), referenceDocs ?? []), plugins);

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
