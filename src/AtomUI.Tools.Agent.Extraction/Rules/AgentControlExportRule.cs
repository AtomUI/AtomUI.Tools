using AtomUI.Tools.Agent.Extraction.Contributors;
using AtomUI.Tools.Agent.Extraction.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Rules;

/// <summary>
/// Component rules over the LLMs export declarations: <c>ATOMUIAGENT005</c> (an exported <c>Kind = Control</c> items control
/// declares <c>ItemData</c>; reported at its <c>LLMsExport</c>) and <c>ATOMUIAGENT008</c> (every public, non-abstract control
/// is exported, excluded as a whole, or in a convention-excluded namespace; reported at the type identifier).
/// </summary>
internal sealed class AgentControlExportRule : IExtractionRule
{
    private const string ControlKind = "control";

    public void Evaluate(RuleContext context)
    {
        var types = context.Knowledge.Types;
        if (types.Control is null)
        {
            return;
        }

        foreach (var type in context.SourceTypes)
        {
            AnalyzeType(context, type, types, context.Knowledge.Exports);
        }
    }

    private static void AnalyzeType(RuleContext context, INamedTypeSymbol type, WellKnownTypes types, ExportDeclarations exports)
    {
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
