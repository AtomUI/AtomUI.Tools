using System.Collections.Immutable;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AtomUI.Tools.Agent.SourceGeneration.Analyzers;

/// <summary>
/// LLMs export declaration rules: <c>ATOMUIAGENT004</c> (group), <c>009</c> (declaration file), <c>010</c> (target type),
/// <c>011</c> (duplicate export) and <c>012</c> (missing member). The declarations are read once per compilation
/// (<see cref="ExportDeclarations"/>, the same reader as the extractors); each recorded problem is reported once, with its ID,
/// location and argument, from the semantic model action of the tree that contains it.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AgentExportDeclarationAnalyzer : DiagnosticAnalyzer
{
    private static readonly ImmutableArray<DiagnosticDescriptor> Rules = ImmutableArray.Create(
        AgentDiagnostics.InvalidGroup,
        AgentDiagnostics.DeclarationOutsideExportsFile,
        AgentDiagnostics.InvalidExportTarget,
        AgentDiagnostics.DuplicateExport,
        AgentDiagnostics.MissingExportMember);

    private static readonly ImmutableDictionary<string, DiagnosticDescriptor> RulesById =
        Rules.ToImmutableDictionary(d => d.Id, StringComparer.Ordinal);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Rules;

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

            var exports = ExportDeclarations.Read(start.Compilation, new WellKnownTypes(start.Compilation), start.CancellationToken);
            if (exports.Problems.Count == 0)
            {
                return;
            }

            start.RegisterSemanticModelAction(model => Report(model, exports));
        });
    }

    private static void Report(SemanticModelAnalysisContext context, ExportDeclarations exports)
    {
        var tree = context.SemanticModel.SyntaxTree;
        foreach (var problem in exports.Problems)
        {
            if (problem.Location.SourceTree == tree && RulesById.TryGetValue(problem.DiagnosticId, out var descriptor))
            {
                context.ReportDiagnostic(Diagnostic.Create(descriptor, problem.Location, problem.MessageArgument));
            }
        }
    }
}
