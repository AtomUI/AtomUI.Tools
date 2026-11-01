using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace AtomUI.Tools.Agent.SourceGeneration.Contributors;

/// <summary>
/// Event knowledge (K17, K19) for every component emitted by <see cref="ComponentContributor"/>. Routed events come from
/// <c>public static readonly</c> <c>RoutedEvent</c> fields of the component and its base chain (Avalonia included) and
/// are merged with a same-named CLR wrapper event; plain CLR events come from source types only. Ordering, the
/// nearest-wins rule (<see cref="NearestWins"/>, keyed by name) and <c>LLMsExclude</c> matching by logical name
/// (<see cref="ExportMemberNames"/>; an excluded event claims its name) are those of <see cref="PropertyContributor"/>.
/// </summary>
internal sealed class EventContributor : IKnowledgeContributor
{
    private const string EventSuffix = "Event";

    public string Id => "builtin.events";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var compilation = context.Compilation;
        var types = new WellKnownTypes(compilation);
        var eventArgs = compilation.GetTypeByMetadataName("System.EventArgs");
        var cancelArgs = compilation.GetTypeByMetadataName("System.ComponentModel.CancelEventArgs");
        foreach (var component in knowledge.Document.Components)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (TypeChain.FindSourceType(component.Id, compilation) is not { } type)
            {
                continue;
            }

            var excluded = context.Exports.ExcludedMemberNames(type);
            var names = new NearestWins();
            foreach (var chainType in TypeChain.Of(type))
            {
                if (!SymbolIds.TryOf(chainType, compilation, out var declaredBy))
                {
                    break;
                }

                var declared = new List<EventKnowledge>();
                var merged = new HashSet<string>(StringComparer.Ordinal);
                var ignored = new HashSet<string>(StringComparer.Ordinal);
                foreach (var field in RoutedFields(chainType, types))
                {
                    if (Routed(field, chainType, context, types, cancelArgs, declaredBy, excluded, merged, ignored) is { } routed)
                    {
                        declared.Add(routed);
                    }
                }

                if (TypeChain.IsSource(chainType, compilation))
                {
                    foreach (var clr in chainType.GetMembers().OfType<IEventSymbol>())
                    {
                        if (IsPlainEvent(clr, merged) && excluded.Contains(clr.Name))
                        {
                            ignored.Add(clr.Name);
                        }
                        else if (Clr(clr, merged, context, eventArgs, cancelArgs, declaredBy) is { } plain)
                        {
                            declared.Add(plain);
                        }
                    }
                }

                declared.Sort((x, y) =>
                {
                    var byName = string.CompareOrdinal(x.Name, y.Name);
                    return byName != 0 ? byName : string.CompareOrdinal(x.Id, y.Id);
                });
                component.Events.AddRange(names.Admit(declared, e => e.Name, ignored));
            }
        }
    }

    internal static IEnumerable<IFieldSymbol> RoutedFields(INamedTypeSymbol type, WellKnownTypes types)
        => type.GetMembers()
               .OfType<IFieldSymbol>()
               .Where(f => f.IsStatic
                           && f.IsReadOnly
                           && f.DeclaredAccessibility == Accessibility.Public
                           && WellKnownTypes.FindBase(f.Type, types.RoutedEvent) is not null)
               .OrderBy(f => f.Name, StringComparer.Ordinal);

    private static EventKnowledge? Routed(
        IFieldSymbol field,
        INamedTypeSymbol owner,
        KnowledgeContext context,
        WellKnownTypes types,
        INamedTypeSymbol? cancelArgs,
        string declaredBy,
        ISet<string> excluded,
        HashSet<string> routedNames,
        HashSet<string> ignored)
    {
        if (RoutedArgs(field, types) is not { } args)
        {
            return null;
        }

        var name = RoutedName(field, context.Compilation);
        // Even an ignored or unusable routed event owns its name: its CLR wrapper is never a plain CLR event.
        routedNames.Add(name);
        var wrapper = FindWrapper(owner, name);
        // The field name, the name without "Event" and the event name (that of the CLR wrapper, if any) all match an exclusion.
        if (excluded.Contains(name) || ExportMemberNames.Of(field, types).Any(excluded.Contains))
        {
            ignored.Add(name);
            return null;
        }

        if (TypeNames.ContainsError(args)
            || !SymbolIds.TryDocId((ISymbol?)wrapper ?? field, out var id))
        {
            return null;
        }

        return new EventKnowledge
        {
            Id = id,
            Name = name,
            Kind = "routed",
            ArgsType = TypeNames.Display(args),
            Cancelable = IsCancelable(args, cancelArgs),
            DeclaredBy = declaredBy,
            Summary = (wrapper is null ? null : DocComments.Summary(wrapper, context.ReferenceDocs))
                      ?? DocComments.Summary(field, context.ReferenceDocs),
        };
    }

    private static EventKnowledge? Clr(
        IEventSymbol clr,
        HashSet<string> merged,
        KnowledgeContext context,
        INamedTypeSymbol? eventArgs,
        INamedTypeSymbol? cancelArgs,
        string declaredBy)
    {
        if (!IsPlainEvent(clr, merged)
            || clr.Type is not INamedTypeSymbol { DelegateInvokeMethod: { } invoke }
            || TypeNames.ContainsError(clr.Type)
            || !SymbolIds.TryDocId(clr, out var id))
        {
            return null;
        }

        ITypeSymbol? args = invoke.Parameters.Length == 2 ? invoke.Parameters[1].Type : eventArgs;
        if (args is null || TypeNames.ContainsError(args))
        {
            return null;
        }

        return new EventKnowledge
        {
            Id = id,
            Name = clr.Name,
            Kind = "clr",
            ArgsType = TypeNames.Display(args),
            Cancelable = IsCancelable(args, cancelArgs),
            DeclaredBy = declaredBy,
            Summary = DocComments.Summary(clr, context.ReferenceDocs),
        };
    }

    /// <summary>The event name of a routed event field: the registered name, else the field name without <c>Event</c>.</summary>
    internal static string RoutedName(IFieldSymbol field, Compilation compilation)
        => RegisteredName(field, compilation) ?? StripSuffix(field.Name);

    /// <summary>The public instance CLR wrapper event of a routed event, declared by <paramref name="owner"/>.</summary>
    internal static IEventSymbol? FindWrapper(INamedTypeSymbol owner, string name)
        => owner.GetMembers(name)
                .OfType<IEventSymbol>()
                .FirstOrDefault(e => e.DeclaredAccessibility == Accessibility.Public && !e.IsStatic);

    /// <summary>The args type of a <c>RoutedEvent&lt;TArgs&gt;</c> field; <c>null</c> for a non-generic routed event (not emitted).</summary>
    internal static ITypeSymbol? RoutedArgs(IFieldSymbol field, WellKnownTypes types)
        => WellKnownTypes.FindBase(field.Type, types.RoutedEventOfT) is { TypeArguments.Length: 1 } generic ? generic.TypeArguments[0] : null;

    /// <summary>A public, non-static, non-override, non-explicit event that is not the CLR wrapper of a routed event.</summary>
    internal static bool IsPlainEvent(IEventSymbol clr, HashSet<string> routedNames)
        => !clr.IsStatic
           && !clr.IsOverride
           && clr.DeclaredAccessibility == Accessibility.Public
           && clr.ExplicitInterfaceImplementations.IsEmpty
           && !routedNames.Contains(clr.Name);

    private static bool IsCancelable(ITypeSymbol args, INamedTypeSymbol? cancelArgs)
        => WellKnownTypes.FindBase(args, cancelArgs) is not null;

    /// <summary>The constant <c>name</c> argument of <c>RoutedEvent.Register&lt;,&gt;</c>; <c>null</c> for metadata or other initializers.</summary>
    internal static string? RegisteredName(IFieldSymbol field, Compilation compilation)
    {
        foreach (var reference in field.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not VariableDeclaratorSyntax { Initializer: { } initializer }
                || !compilation.ContainsSyntaxTree(initializer.SyntaxTree))
            {
                continue;
            }

            var operation = compilation.GetSemanticModel(initializer.SyntaxTree).GetOperation(initializer.Value);
            while (operation is IConversionOperation or IParenthesizedOperation)
            {
                operation = operation is IConversionOperation conversion ? conversion.Operand : ((IParenthesizedOperation)operation).Operand;
            }

            if (operation is IInvocationOperation invocation
                && string.Equals(invocation.TargetMethod.Name, "Register", StringComparison.Ordinal))
            {
                var name = invocation.Arguments.FirstOrDefault(a => a.Parameter is not null
                                                                    && string.Equals(a.Parameter.Name, "name", StringComparison.Ordinal));
                if (name?.Value.ConstantValue is { HasValue: true, Value: string { Length: > 0 } value })
                {
                    return value;
                }
            }
        }

        return null;
    }

    internal static string StripSuffix(string fieldName)
        => fieldName.Length > EventSuffix.Length && fieldName.EndsWith(EventSuffix, StringComparison.Ordinal)
            ? fieldName.Substring(0, fieldName.Length - EventSuffix.Length)
            : fieldName;
}
