using System.Collections.Concurrent;
using System.Collections.Immutable;
using AtomUI.Tools.Agent.SourceGeneration.Contributors;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace AtomUI.Tools.Agent.SourceGeneration.Analyzers;

/// <summary>
/// <c>ATOMUIAGENT003</c>: inside a type exported by <c>LLMsExport</c>, a constant pseudo class passed to
/// <c>PseudoClasses.Set(name, …)</c> or <c>PseudoClasses.Add(name)</c> must be declared by <c>[PseudoClasses]</c> on the type
/// or its base chain. Non-constant names cannot be checked and are ignored.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AgentPseudoClassAnalyzer : DiagnosticAnalyzer
{
    private const string SetMethod = "Set";
    private const string AddMethod = "Add";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(AgentDiagnostics.UndeclaredPseudoClass);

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
            if (types.PseudoClasses is null || types.PseudoClassesAttribute is null)
            {
                return;
            }

            var exports = ExportDeclarations.Read(start.Compilation, types, start.CancellationToken);
            if (exports.Components.Count == 0)
            {
                return;
            }

            var declared = new ConcurrentDictionary<INamedTypeSymbol, HashSet<string>>(SymbolEqualityComparer.Default);
            start.RegisterOperationAction(operation => AnalyzeInvocation(operation, types, exports, declared), OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        WellKnownTypes types,
        ExportDeclarations exports,
        ConcurrentDictionary<INamedTypeSymbol, HashSet<string>> declared)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (PseudoClassArgument(invocation, types.PseudoClasses!) is not { } argument
            || argument.Value.ConstantValue is not { HasValue: true, Value: string name })
        {
            return;
        }

        var component = context.ContainingSymbol as INamedTypeSymbol ?? context.ContainingSymbol.ContainingType;
        if (component is null || exports.FindComponent(component) is null)
        {
            return;
        }

        var names = declared.GetOrAdd(component, type => DeclaredNames(type, types));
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
