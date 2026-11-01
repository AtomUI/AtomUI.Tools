using System.Collections.Immutable;
using AtomUI.Tools.Agent.SourceGeneration.Contributors;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AtomUI.Tools.Agent.SourceGeneration.Analyzers;

/// <summary>
/// Component rules over the LLMs export declarations: <c>ATOMUIAGENT005</c> (an exported <c>Kind = Control</c> items control
/// declares <c>ItemData</c>; reported at its <c>LLMsExport</c>) and <c>ATOMUIAGENT008</c> (every public, non-abstract control
/// is exported, excluded as a whole, or in a convention-excluded namespace; reported at the type identifier).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AgentControlExportAnalyzer : DiagnosticAnalyzer
{
    private const string ControlKind = "control";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        AgentDiagnostics.MissingItemData,
        AgentDiagnostics.UndeclaredControl);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (!AgentDiagnostics.IsEnabled(start.Options))
            {
                return;
            }

            var types = new WellKnownTypes(start.Compilation);
            if (types.Control is null)
            {
                return;
            }

            var exports = ExportDeclarations.Read(start.Compilation, types, start.CancellationToken);
            start.RegisterSymbolAction(symbol => AnalyzeType(symbol, types, exports), SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context, WellKnownTypes types, ExportDeclarations exports)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (exports.FindComponent(type) is { } export)
        {
            if (string.Equals(export.Kind, ControlKind, StringComparison.Ordinal)
                && export.ItemData.Count == 0
                && WellKnownTypes.FindBase(type, types.ItemsControl) is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(AgentDiagnostics.MissingItemData, export.Location ?? Location.None, type.Name));
            }

            return;
        }

        if (IsUndeclaredControl(type, types, exports))
        {
            AgentDiagnostics.Report(context.ReportDiagnostic, AgentDiagnostics.UndeclaredControl, type, type.Name);
        }
    }

    private static bool IsUndeclaredControl(INamedTypeSymbol type, WellKnownTypes types, ExportDeclarations exports)
        => type.TypeKind == TypeKind.Class
           && !type.IsAbstract
           && ComponentContributor.IsPublicApi(type)
           && WellKnownTypes.FindBase(type, types.Control) is not null
           && !exports.IsTypeExcluded(type)
           && !ExportDeclarations.IsConventionExcluded(type);
}
