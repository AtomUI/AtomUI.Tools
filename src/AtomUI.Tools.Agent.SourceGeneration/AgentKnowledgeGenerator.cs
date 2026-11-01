using System.Collections.Immutable;
using System.Text;
using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace AtomUI.Tools.Agent.SourceGeneration;

/// <summary>
/// Host for the agent knowledge pipeline. Reads the opt-in switch and the generator selection first and returns
/// before any semantic work when this generator is not the selected one (generator ids compare case-insensitively). When selected, runs the built-in generic
/// contributors, then the product contributors from <see cref="CreateContributors"/>, and emits the manifest constant.
/// </summary>
public abstract class AgentKnowledgeGenerator : IIncrementalGenerator
{
    protected abstract string GeneratorId { get; }

    protected virtual IReadOnlyList<IKnowledgeContributor> CreateContributors() => Array.Empty<IKnowledgeContributor>();

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var generatorId = GeneratorId;
        // Zero or one options value: when the switch is off or another generator is selected the pipeline is empty,
        // so the compilation and additional files are never inspected and no source is added.
        var selected = context.AnalyzerConfigOptionsProvider
                              .Select((provider, _) => KnowledgeOptions.From(provider.GlobalOptions))
                              .SelectMany((options, _) => IsSelected(options, generatorId)
                                  ? ImmutableArray.Create(options)
                                  : ImmutableArray<KnowledgeOptions>.Empty);

        var inputs = selected.Combine(context.CompilationProvider)
                             .Combine(context.AdditionalTextsProvider.Collect())
                             .Combine(context.AnalyzerConfigOptionsProvider);

        context.RegisterSourceOutput(inputs, (output, input) =>
        {
            var (((options, compilation), additionalFiles), configOptions) = input;
            Execute(output, options, compilation, additionalFiles, configOptions);
        });
    }

    private static bool IsSelected(KnowledgeOptions options, string generatorId)
        => options.Enabled && string.Equals(options.GeneratorId, generatorId, StringComparison.OrdinalIgnoreCase);

    private void Execute(
        SourceProductionContext output,
        KnowledgeOptions options,
        Compilation compilation,
        ImmutableArray<AdditionalText> additionalFiles,
        AnalyzerConfigOptionsProvider configOptions)
    {
        var cancellationToken = output.CancellationToken;
        var document = new KnowledgeDocument();
        var referenceDocs = XmlDocIndex.SelectReferenceDocs(additionalFiles, configOptions);
        var knowledgeContext = new KnowledgeContext(compilation, options, additionalFiles, referenceDocs, cancellationToken);
        var builder = new KnowledgeBuilder(document);
        foreach (var contributor in BuiltInContributors.Create())
        {
            cancellationToken.ThrowIfCancellationRequested();
            contributor.Contribute(knowledgeContext, builder);
        }

        foreach (var contributor in CreateContributors())
        {
            cancellationToken.ThrowIfCancellationRequested();
            contributor.Contribute(knowledgeContext, builder);
        }

        var json = KnowledgeJsonWriter.Write(document);
        output.AddSource(ManifestSourceWriter.HintName, SourceText.From(ManifestSourceWriter.Write(compilation.AssemblyName ?? "", json), Encoding.UTF8));
    }
}
