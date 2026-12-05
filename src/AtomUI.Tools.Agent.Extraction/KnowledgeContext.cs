using AtomUI.Tools.Agent.Extraction.Symbols;
using Microsoft.CodeAnalysis;
using AtomUI.Tools.Agent.Extraction.Themes;

namespace AtomUI.Tools.Agent.Extraction;

/// <summary>Inputs shared by the built-in extraction and documentation rules.</summary>
public sealed class KnowledgeContext
{
    private readonly Lazy<ExportDeclarations> _exports;
    private readonly Lazy<WellKnownTypes> _types;
    private readonly Lazy<ThemeContract> _theme;
    private readonly Lazy<TokenCatalog> _tokens;
    private readonly Lazy<INamedTypeSymbol[]> _ownTypes;
    private readonly Lazy<AxamlThemeReader> _axaml;
    private readonly Lazy<IReadOnlyList<AxamlTheme>> _axamlThemes;

    public KnowledgeContext(
        Compilation compilation,
        KnowledgeOptions options,
        IReadOnlyList<AdditionalText> referenceDocs,
        CancellationToken cancellationToken = default,
        IReadOnlyList<ThemeSource>? themeFiles = null)
    {
        Compilation = compilation;
        Options = options;
        CancellationToken = cancellationToken;
        ReferenceDocs = new XmlDocIndex(compilation, referenceDocs, cancellationToken);
        _types = new Lazy<WellKnownTypes>(() => new WellKnownTypes(compilation));
        _exports = new Lazy<ExportDeclarations>(() => ExportDeclarations.Read(compilation, Types, cancellationToken));
        _theme = new Lazy<ThemeContract>(() => ThemeContract.Read(compilation, cancellationToken));
        _tokens = new Lazy<TokenCatalog>(() => TokenCatalog.Read(this));
        _ownTypes = new Lazy<INamedTypeSymbol[]>(() => ThemeContract.Types(compilation.Assembly.GlobalNamespace, cancellationToken).ToArray());
        _axaml = new Lazy<AxamlThemeReader>(() => new AxamlThemeReader(this));
        _axamlThemes = new Lazy<IReadOnlyList<AxamlTheme>>(() => themeFiles is { Count: > 0 } ? Axaml.Read(themeFiles, cancellationToken) : []);
    }

    public Compilation Compilation { get; }
    public KnowledgeOptions Options { get; }
    public CancellationToken CancellationToken { get; }

    public bool HasExportDeclarations => Compilation.Assembly.GetAttributes().Any(attribute =>
        WellKnownTypes.Is(attribute, Types.LLMsExportAttribute)
        || WellKnownTypes.Is(attribute, Types.LLMsExportDataTypesAttribute)
        || WellKnownTypes.Is(attribute, Types.LLMsExcludeAttribute));

    internal AxamlThemeReader Axaml => _axaml.Value;
    internal IReadOnlyList<AxamlTheme> AxamlThemes => _axamlThemes.Value;
    internal ThemeContract Theme => _theme.Value;
    internal TokenCatalog Tokens => _tokens.Value;
    internal IReadOnlyList<INamedTypeSymbol> OwnTypes => _ownTypes.Value;

    internal WellKnownTypes Types => _types.Value;
    internal XmlDocIndex ReferenceDocs { get; }
    internal ExportDeclarations Exports => _exports.Value;
}
