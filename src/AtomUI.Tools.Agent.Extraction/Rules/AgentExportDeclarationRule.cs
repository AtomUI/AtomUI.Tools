using System.Collections.Immutable;
using AtomUI.Tools.Agent.Extraction.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Rules;

/// <summary>
/// LLMs export declaration rules: <c>ATOMUIAGENT004</c> (group), <c>009</c> (declaration file), <c>010</c> (target type),
/// <c>011</c> (duplicate export) and <c>012</c> (missing member). The declarations are read once per compilation
/// (<see cref="ExportDeclarations"/>, the same reader as the extractors); each recorded problem is reported once, with its ID,
/// location and argument, from the semantic model action of the tree that contains it.
/// </summary>
internal sealed class AgentExportDeclarationRule : IExtractionRule
{
    private static readonly ImmutableArray<DiagnosticDescriptor> Rules = ImmutableArray.Create(
        AgentDiagnostics.InvalidGroup,
        AgentDiagnostics.DeclarationOutsideExportsFile,
        AgentDiagnostics.InvalidExportTarget,
        AgentDiagnostics.DuplicateExport,
        AgentDiagnostics.MissingExportMember);

    private static readonly ImmutableDictionary<string, DiagnosticDescriptor> RulesById =
        Rules.ToImmutableDictionary(d => d.Id, StringComparer.Ordinal);

    public void Evaluate(RuleContext context)
    {
        foreach (var problem in context.Knowledge.Exports.Problems)
        {
            if (problem.Location.SourceTree is { } tree && context.IsSourceTree(tree)
                && RulesById.TryGetValue(problem.DiagnosticId, out var descriptor))
            {
                context.ReportDiagnostic(Diagnostic.Create(descriptor, problem.Location, problem.MessageArgument));
            }
        }
    }
}
