using AtomUI.Tools.Agent.Extraction.Contributors;
using AtomUI.Tools.Agent.Extraction.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Rules;

/// <summary>
/// <c>ATOMUIAGENT006</c>: an <c>[Obsolete]</c> message must follow one of the deprecation formats recognized by
/// <see cref="ObsoleteParser"/>; an attribute without a message is reported too. Only public API is checked (public types and
/// public members of public types, containing types included): the extractors emit nothing else.
/// </summary>
internal sealed class AgentObsoleteRule : IExtractionRule
{
    public void Evaluate(RuleContext context)
    {
        foreach (var type in context.SourceTypes)
        {
            AnalyzeSymbol(context, type);
            foreach (var member in type.GetMembers())
            {
                if (member is IFieldSymbol or IPropertySymbol or IEventSymbol or IMethodSymbol && context.IsSourceSymbol(member))
                {
                    AnalyzeSymbol(context, member);
                }
            }
        }
    }

    private static void AnalyzeSymbol(RuleContext context, ISymbol symbol)
    {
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
