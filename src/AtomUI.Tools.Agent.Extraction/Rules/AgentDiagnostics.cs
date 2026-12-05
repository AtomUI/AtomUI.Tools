using System.Collections.Immutable;
using AtomUI.Tools.Agent.Extraction.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Rules;

// RS2008 tracks Analyzer packages. These descriptors are used by the standalone tool.
#pragma warning disable RS2008

/// <summary>
/// The <c>ATOMUIAGENT001</c>–<c>012</c> rules: code conventions (<c>code-conventions.md</c>) and LLMs export declarations
/// (<c>llms-exports.md</c>). They guard what the knowledge extractors read and run from the extraction tool.
/// </summary>
public static class AgentDiagnostics
{
    public const string Category = "AtomUI.Tools.Agent";

    public static readonly DiagnosticDescriptor MissingMemberSummary = Create(
        "ATOMUIAGENT001",
        "Exported type member has no summary",
        "Public member '{0}' of exported type '{1}' has no English <summary>");

    public static readonly DiagnosticDescriptor MissingEnumMemberSummary = Create(
        "ATOMUIAGENT002",
        "Public enum member has no summary",
        "Member '{0}' of public enum '{1}' has no <summary>");

    public static readonly DiagnosticDescriptor UndeclaredPseudoClass = Create(
        "ATOMUIAGENT003",
        "Pseudo class is not declared",
        "Pseudo class '{0}' is used by component '{1}' but is not declared in [PseudoClasses]");

    public static readonly DiagnosticDescriptor InvalidGroup = Create(
        ExportDeclarations.GroupRule,
        "LLMs export group is not kebab-case or spans categories",
        "LLMs export group '{0}' is not kebab-case or is used in more than one category");

    public static readonly DiagnosticDescriptor MissingItemData = Create(
        "ATOMUIAGENT005",
        "Exported items control declares no item data",
        "Component '{0}' derives from ItemsControl but its LLMsExport declares no ItemData");

    public static readonly DiagnosticDescriptor UnconventionalObsoleteMessage = Create(
        "ATOMUIAGENT006",
        "Obsolete message does not follow the deprecation format",
        "The [Obsolete] message of '{0}' must read 'Use {{replacement}} instead.' or 'Removed in {{version}}; use {{replacement}} instead.'");

    public static readonly DiagnosticDescriptor MissingTypeConverterExample = Create(
        "ATOMUIAGENT007",
        "Type converter type has no remarks example",
        "Type '{0}' has [TypeConverter] but its <remarks> contain no <example>");

    public static readonly DiagnosticDescriptor UndeclaredControl = Create(
        "ATOMUIAGENT008",
        "Public control is neither exported nor excluded",
        "Public control '{0}' is neither exported by LLMsExport nor excluded by LLMsExclude");

    public static readonly DiagnosticDescriptor DeclarationOutsideExportsFile = Create(
        ExportDeclarations.FileRule,
        "LLMs export declaration outside Properties/LLMsExports.cs",
        "[assembly: {0}] must be declared in Properties/LLMsExports.cs");

    public static readonly DiagnosticDescriptor InvalidExportTarget = Create(
        ExportDeclarations.TargetRule,
        "LLMs export target is not a public type of this assembly",
        "'{0}' is not a public type declared in this assembly");

    public static readonly DiagnosticDescriptor DuplicateExport = Create(
        ExportDeclarations.DuplicateRule,
        "Type exported more than once or both exported and excluded",
        "'{0}' is exported more than once, or both exported and excluded");

    public static readonly DiagnosticDescriptor MissingExportMember = Create(
        ExportDeclarations.MemberRule,
        "LLMs export references a member that does not exist",
        "'{0}' does not exist or is not public");

    public static readonly DiagnosticDescriptor InvalidThemeMapping = Create(
        "ATOMUIAGENT013", "Invalid theme mapping", "Theme mapping in '{0}': {1}");

    public static readonly DiagnosticDescriptor InvalidThemeShape = Create(
        "ATOMUIAGENT014", "Invalid theme role shape", "Theme mapping in '{0}': {1}");

    public static readonly DiagnosticDescriptor OrphanTokenSet = Create(
        "ATOMUIAGENT015", "Component Token set has no component", "Token set '{0}' has no matching component in assembly '{1}'");

    public static readonly DiagnosticDescriptor InvalidTokenEntry = Create(
        "ATOMUIAGENT016", "Component Token reference is incomplete", "Token set '{0}': {1}");

    /// <summary>All rules in ID order.</summary>
    public static ImmutableArray<DiagnosticDescriptor> All { get; } = ImmutableArray.Create(
        MissingMemberSummary,
        MissingEnumMemberSummary,
        UndeclaredPseudoClass,
        InvalidGroup,
        MissingItemData,
        UnconventionalObsoleteMessage,
        MissingTypeConverterExample,
        UndeclaredControl,
        DeclarationOutsideExportsFile,
        InvalidExportTarget,
        DuplicateExport,
        MissingExportMember, InvalidThemeMapping, InvalidThemeShape, OrphanTokenSet, InvalidTokenEntry);

    /// <summary>Reports at the symbol's first source location (its identifier).</summary>
    internal static void Report(Action<Diagnostic> report, DiagnosticDescriptor descriptor, ISymbol symbol, params object[] arguments)
    {
        var location = symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None;
        report(Diagnostic.Create(descriptor, location, arguments));
    }

    private static DiagnosticDescriptor Create(string id, string title, string messageFormat)
        => new DiagnosticDescriptor(id, title, messageFormat, Category, DiagnosticSeverity.Warning, isEnabledByDefault: true);
}
#pragma warning restore RS2008
