using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AtomUI.Tools.Agent.Extraction.Rules;
using Microsoft.CodeAnalysis;
using Shouldly;

namespace AtomUI.Tools.Agent.Extraction.Tests;

internal static class RuleHarness
{
    public const string SourcePath = "Fixture/Source.cs";
    public const string ExportsPath = "Properties/LLMsExports.cs";
    public const string ReferenceDocsPath = "refs/Avalonia.Base.xml";

    private static readonly Lazy<Dictionary<(string Rule, string Fixture), string>> Baseline = new(LoadBaseline);

    public static ImmutableArray<Diagnostic> Run(IExtractionRule rule, string source, string? referenceDocs = null)
        => Run(rule, [(SourcePath, source)], referenceDocs);

    public static ImmutableArray<Diagnostic> Run(IExtractionRule rule,
        IEnumerable<(string Path, string Source)> sources, string? referenceDocs = null)
    {
        var compilation = ExtractionHarness.CreateCompilation(sources);
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        var context = new KnowledgeContext(compilation, new(),
            referenceDocs is null ? [] : [new InMemoryAdditionalText(ReferenceDocsPath, referenceDocs)]);
        var diagnostics = RuleRunner.Check(context, [rule]).ToImmutableArray();

        var fingerprint = string.Join("\n", compilation.SyntaxTrees.Select(t => t.FilePath + "\n" + t.GetText()));
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint + "\n" + referenceDocs)));
        var baselineKey = (rule.GetType().Name, key);
        Baseline.Value.ShouldContainKey(baselineKey);
        var expected = Baseline.Value[baselineKey];
        JsonSerializer.Serialize(diagnostics.Select(d => new
        {
            d.Id,
            Severity = d.Severity.ToString(),
            Message = d.GetMessage(System.Globalization.CultureInfo.InvariantCulture),
            Path = d.Location.GetLineSpan().Path,
            Start = d.Location.SourceSpan.Start,
            Length = d.Location.SourceSpan.Length,
        }).OrderBy(d => d.Id).ThenBy(d => d.Path).ThenBy(d => d.Start)).ShouldBe(expected);

        return diagnostics;
    }

    public static string LocatedText(Diagnostic diagnostic)
        => diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);

    private static Dictionary<(string, string), string> LoadBaseline()
    {
        using var stream = typeof(RuleHarness).Assembly.GetManifestResourceStream("LegacyDiagnostics.jsonl")!;
        using var reader = new StreamReader(stream);
        var entries = new Dictionary<(string, string), string>();
        while (reader.ReadLine() is { } line)
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            if (root.GetProperty("Enabled").GetBoolean())
            {
                var rule = root.GetProperty("Rule").GetString()!.Replace("Analyzer", "Rule", StringComparison.Ordinal);
                entries[(rule, root.GetProperty("Fixture").GetString()!)] = root.GetProperty("Diagnostics").GetRawText();
            }
        }

        return entries;
    }
}
