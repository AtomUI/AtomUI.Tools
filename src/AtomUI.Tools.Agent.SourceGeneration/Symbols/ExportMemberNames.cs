using AtomUI.Tools.Agent.SourceGeneration.Contributors;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>
/// The logical names by which <c>LLMsExclude(typeof(T), member)</c> matches a public member: a property, method or event
/// name; an Avalonia property field name, that name without <c>Property</c> and the registered property name; a routed event
/// field name, that name without <c>Event</c> and the registered event name; an enum member name. Members that are not
/// public (or are compiler generated) have none. Registered names are read only when a compilation is given (source
/// registrations), so the extractors, the declaration reader (<c>ATOMUIAGENT012</c>) and the analyzers match alike.
/// </summary>
internal static class ExportMemberNames
{
    /// <summary>
    /// The logical names of one member, in declaration form first, without duplicates; empty when it is not a public
    /// exportable member. With <paramref name="compilation"/>, an Avalonia property or routed event field also yields its
    /// registered name.
    /// </summary>
    public static IEnumerable<string> Of(ISymbol member, WellKnownTypes types, Compilation? compilation = null)
        => Names(member, types, compilation).Distinct(StringComparer.Ordinal);

    private static IEnumerable<string> Names(ISymbol member, WellKnownTypes types, Compilation? compilation)
    {
        if (member is null)
        {
            throw new ArgumentNullException(nameof(member));
        }

        if (member.DeclaredAccessibility != Accessibility.Public || member.IsImplicitlyDeclared)
        {
            yield break;
        }

        switch (member)
        {
            case IPropertySymbol { IsIndexer: false } property:
                yield return property.Name;
                break;
            case IEventSymbol @event:
                yield return @event.Name;
                break;
            case IMethodSymbol { MethodKind: MethodKind.Ordinary } method:
                yield return method.Name;
                break;
            case IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum, HasConstantValue: true } enumMember:
                yield return enumMember.Name;
                break;
            case IFieldSymbol { IsStatic: true } field when WellKnownTypes.FindBase(field.Type, types.AvaloniaProperty) is not null:
                yield return field.Name;
                if (AvaloniaPropertyResolver.Stem(field.Name) is var stem && stem != field.Name)
                {
                    yield return stem;
                }

                if (compilation is not null && AvaloniaPropertyResolver.Resolve(field, compilation, types) is { } resolved)
                {
                    yield return resolved.Name;
                }

                break;
            case IFieldSymbol { IsStatic: true } field when WellKnownTypes.FindBase(field.Type, types.RoutedEvent) is not null:
                yield return field.Name;
                if (EventContributor.StripSuffix(field.Name) is var routed && routed != field.Name)
                {
                    yield return routed;
                }

                if (compilation is not null && EventContributor.RegisteredName(field, compilation) is { } registered)
                {
                    yield return registered;
                }

                break;
        }
    }

    /// <summary>The logical names (registered names included) of every public member of <paramref name="type"/> and its base chain.</summary>
    public static HashSet<string> OfChain(INamedTypeSymbol type, WellKnownTypes types, Compilation compilation)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var chainType in TypeChain.Of(type))
        {
            foreach (var member in chainType.GetMembers())
            {
                names.UnionWith(Of(member, types, compilation));
            }
        }

        return names;
    }
}
