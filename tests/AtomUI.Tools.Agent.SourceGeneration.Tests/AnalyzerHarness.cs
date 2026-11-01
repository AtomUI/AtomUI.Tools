using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

/// <summary>Runs one analyzer over fixture sources (each with its path) with the knowledge switch on or off.</summary>
internal static class AnalyzerHarness
{
    public const string SourcePath = "Fixture/Source.cs";

    /// <summary>The path of the LLMs export declaration file.</summary>
    public const string ExportsPath = "Properties/LLMsExports.cs";

    public const string ReferenceDocsPath = "refs/Avalonia.Base.xml";

    /// <summary>Runs over a single source at <see cref="SourcePath"/>.</summary>
    public static ImmutableArray<Diagnostic> Run(DiagnosticAnalyzer analyzer, string source, bool enabled = true, string? referenceDocs = null)
        => Run(analyzer, new[] { (SourcePath, source) }, enabled, referenceDocs);

    /// <param name="referenceDocs">Optional XML documentation passed as an <c>AdditionalFiles</c> item marked <c>ReferenceDocs</c>.</param>
    public static ImmutableArray<Diagnostic> Run(
        DiagnosticAnalyzer analyzer,
        IEnumerable<(string Path, string Source)> sources,
        bool enabled = true,
        string? referenceDocs = null)
    {
        var compilation = GeneratorHarness.CreateCompilation(sources);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            throw new InvalidOperationException("Fixture does not compile:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }

        var globalOptions = new Dictionary<string, string>();
        if (enabled)
        {
            globalOptions["build_property.AtomUIAgentKnowledge"] = "true";
        }

        var exceptions = new List<Exception>();
        var additionalFiles = ImmutableArray<AdditionalText>.Empty;
        Dictionary<string, IDictionary<string, string>>? fileOptions = null;
        if (referenceDocs is not null)
        {
            additionalFiles = ImmutableArray.Create<AdditionalText>(new InMemoryAdditionalText(ReferenceDocsPath, referenceDocs));
            fileOptions = new Dictionary<string, IDictionary<string, string>>
            {
                [ReferenceDocsPath] = new Dictionary<string, string>
                {
                    ["build_metadata.AdditionalFiles.AtomUIAgentKnowledgeKind"] = "ReferenceDocs",
                },
            };
        }

        var options = new AnalyzerOptions(
            additionalFiles,
            new GeneratorHarness.TestAnalyzerConfigOptionsProvider(globalOptions, fileOptions));
        var analyzerOptions = new CompilationWithAnalyzersOptions(
            options,
            onAnalyzerException: (exception, _, _) => exceptions.Add(exception),
            concurrentAnalysis: false,
            logAnalyzerExecutionTime: false);
        var diagnostics = compilation.WithAnalyzers(ImmutableArray.Create(analyzer), analyzerOptions)
                                     .GetAnalyzerDiagnosticsAsync()
                                     .GetAwaiter()
                                     .GetResult();
        if (exceptions.Count > 0)
        {
            throw new AggregateException(exceptions);
        }

        return diagnostics;
    }

    /// <summary>The source text covered by the diagnostic's location.</summary>
    public static string LocatedText(Diagnostic diagnostic)
        => diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);
}
