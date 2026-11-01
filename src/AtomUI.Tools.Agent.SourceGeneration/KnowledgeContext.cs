using System.Collections.Immutable;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration;

/// <summary>Inputs available to every <see cref="IKnowledgeContributor"/>.</summary>
public sealed class KnowledgeContext
{
    private readonly Lazy<ExportDeclarations> _exports;

    public KnowledgeContext(
        Compilation compilation,
        KnowledgeOptions options,
        ImmutableArray<AdditionalText> additionalFiles,
        CancellationToken cancellationToken)
        : this(compilation, options, additionalFiles, Array.Empty<AdditionalText>(), cancellationToken)
    {
    }

    internal KnowledgeContext(
        Compilation compilation,
        KnowledgeOptions options,
        ImmutableArray<AdditionalText> additionalFiles,
        IReadOnlyList<AdditionalText> referenceDocs,
        CancellationToken cancellationToken)
    {
        Compilation = compilation;
        Options = options;
        AdditionalFiles = additionalFiles;
        CancellationToken = cancellationToken;
        ReferenceDocs = new XmlDocIndex(compilation, referenceDocs, cancellationToken);
        _exports = new Lazy<ExportDeclarations>(
            () => ExportDeclarations.Read(compilation, new WellKnownTypes(compilation), cancellationToken),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public Compilation Compilation { get; }

    public KnowledgeOptions Options { get; }

    public ImmutableArray<AdditionalText> AdditionalFiles { get; }

    public CancellationToken CancellationToken { get; }

    /// <summary>
    /// XML documentation of referenced assemblies, from the additional files marked
    /// <c>AtomUIAgentKnowledgeKind=ReferenceDocs</c>; parsed on first use, once per execution.
    /// </summary>
    internal XmlDocIndex ReferenceDocs { get; }

    /// <summary>
    /// The assembly-level LLMs export declarations (<c>Properties/LLMsExports.cs</c>); read on first use, once per execution.
    /// </summary>
    internal ExportDeclarations Exports => _exports.Value;
}
