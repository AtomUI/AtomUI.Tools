using System.Collections.Immutable;
using AtomUI.Tools.Agent.SourceGeneration.Contributors;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AtomUI.Tools.Agent.SourceGeneration.Analyzers;

/// <summary>
/// <c>ATOMUIAGENT006</c>: an <c>[Obsolete]</c> message must follow one of the deprecation formats recognized by
/// <see cref="ObsoleteParser"/>; an attribute without a message is reported too. Only public API is checked (public types and
/// public members of public types, containing types included): the extractors emit nothing else.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AgentObsoleteAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(AgentDiagnostics.UnconventionalObsoleteMessage);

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

            start.RegisterSymbolAction(
                AnalyzeSymbol,
                SymbolKind.NamedType,
                SymbolKind.Method,
                SymbolKind.Property,
                SymbolKind.Event,
                SymbolKind.Field);
        });
    }

    private static void AnalyzeSymbol(SymbolAnalysisContext context)
    {
        var symbol = context.Symbol;
        if (symbol.IsImplicitlyDeclared || !IsPublicApi(symbol))
        {
            return;
        }

        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass is { } type
                && string.Equals(type.ToDisplayString(), ObsoleteParser.ObsoleteAttributeName, StringComparison.Ordinal)
                && ObsoleteParser.ParseReplacement(ObsoleteParser.Parse(attribute).Message) is null)
            {
                AgentDiagnostics.Report(context.ReportDiagnostic, AgentDiagnostics.UnconventionalObsoleteMessage, symbol, symbol.Name);
            }
        }
    }

    private static bool IsPublicApi(ISymbol symbol)
        => symbol is INamedTypeSymbol type
            ? ComponentContributor.IsPublicApi(type)
            : symbol.DeclaredAccessibility == Accessibility.Public
              && symbol.ContainingType is { } containing
              && ComponentContributor.IsPublicApi(containing);
}
