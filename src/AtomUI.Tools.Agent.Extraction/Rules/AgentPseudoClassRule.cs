using AtomUI.Tools.Agent.Extraction.Contributors;
using AtomUI.Tools.Agent.Extraction.Symbols;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace AtomUI.Tools.Agent.Extraction.Rules;

/// <summary>
/// <c>ATOMUIAGENT003</c>: inside a type exported by <c>LLMsExport</c>, a constant pseudo class passed to
/// <c>PseudoClasses.Set(name, …)</c> or <c>PseudoClasses.Add(name)</c> must be declared by <c>[PseudoClasses]</c> on the type
/// or its base chain. Non-constant names cannot be checked and are ignored.
/// </summary>
internal sealed class AgentPseudoClassRule : IExtractionRule
{
    private const string SetMethod = "Set";
    private const string AddMethod = "Add";

    public void Evaluate(RuleContext context)
    {
        var knowledge = context.Knowledge;
        var types = knowledge.Types;
        if (types.PseudoClasses is null || types.PseudoClassesAttribute is null || knowledge.Exports.Components.Count == 0)
        {
            return;
        }

        var declared = new Dictionary<INamedTypeSymbol, HashSet<string>>(SymbolEqualityComparer.Default);
        foreach (var tree in knowledge.Compilation.SyntaxTrees.Where(context.IsSourceTree))
        {
            knowledge.CancellationToken.ThrowIfCancellationRequested();
            var semantic = knowledge.Compilation.GetSemanticModel(tree);
            foreach (var expression in tree.GetRoot(knowledge.CancellationToken).DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (semantic.GetOperation(expression, knowledge.CancellationToken) is IInvocationOperation invocation)
                {
                    AnalyzeInvocation(context, types, semantic, invocation, declared);
                }
            }
        }
    }

    private static void AnalyzeInvocation(
        RuleContext context, WellKnownTypes types, SemanticModel semantic, IInvocationOperation invocation,
        Dictionary<INamedTypeSymbol, HashSet<string>> declared)
    {
        if (PseudoClassArgument(invocation, types.PseudoClasses!) is not { } argument
            || argument.Value.ConstantValue is not { HasValue: true, Value: string name })
        {
            return;
        }

        var containing = semantic.GetEnclosingSymbol(invocation.Syntax.SpanStart, context.Knowledge.CancellationToken);
        var component = containing as INamedTypeSymbol ?? containing?.ContainingType;
        if (component is null || context.Knowledge.Exports.FindComponent(component) is null)
        {
            return;
        }

        if (!declared.TryGetValue(component, out var names))
        {
            names = DeclaredNames(component, types);
            declared.Add(component, names);
        }
        if (!names.Contains(name))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                AgentDiagnostics.UndeclaredPseudoClass,
                argument.Value.Syntax.GetLocation(),
                name,
                component.Name));
        }
    }

    /// <summary>
    /// The name argument of <c>IPseudoClasses.Add(name)</c> (declared on <c>IPseudoClasses</c> or called through a
    /// receiver statically typed <c>IPseudoClasses</c>, so style-class calls such as <c>Classes.Add</c> are not matched)
    /// or of the <c>PseudoClassesExtensions.Set(this IPseudoClasses, name, value)</c> extension; <c>null</c> for other calls.
    /// </summary>
    private static IArgumentOperation? PseudoClassArgument(IInvocationOperation invocation, INamedTypeSymbol pseudoClasses)
    {
        var method = invocation.TargetMethod;
        int ordinal;
        if (string.Equals(method.Name, SetMethod, StringComparison.Ordinal)
            && method.IsExtensionMethod
            && method.Parameters.Length == 3
            && IsPseudoClasses(method.Parameters[0].Type, pseudoClasses))
        {
            ordinal = 1;
        }
        else if (string.Equals(method.Name, AddMethod, StringComparison.Ordinal)
                 && !method.IsStatic
                 && method.Parameters.Length == 1
                 && (IsPseudoClasses(method.ContainingType, pseudoClasses) || IsPseudoClasses(invocation.Instance?.Type, pseudoClasses)))
        {
            ordinal = 0;
        }
        else
        {
            return null;
        }

        return invocation.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == ordinal);
    }

    private static bool IsPseudoClasses(ITypeSymbol? type, INamedTypeSymbol pseudoClasses)
        => SymbolEqualityComparer.Default.Equals(type, pseudoClasses);

    private static HashSet<string> DeclaredNames(INamedTypeSymbol component, WellKnownTypes types)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var chainType in TypeChain.Of(component))
        {
            foreach (var attribute in chainType.GetAttributes())
            {
                if (WellKnownTypes.Is(attribute, types.PseudoClassesAttribute))
                {
                    names.UnionWith(PseudoClassContributor.Names(attribute));
                }
            }
        }

        return names;
    }
}
