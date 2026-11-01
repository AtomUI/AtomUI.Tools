using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Contributors;

/// <summary>
/// Component discovery and identity (K5, K9, K27): every component exported by <c>LLMsExport</c>
/// (<see cref="KnowledgeContext.Exports"/>; public API of this assembly only), with kind, category output ID, group,
/// namespace, summary, base type chain and Avalonia name conflicts. Components are ordered by id.
/// </summary>
internal sealed class ComponentContributor : IKnowledgeContributor
{
    private static readonly string[] ConflictNamespaces =
    {
        "Avalonia.Controls",
        "Avalonia.Controls.Primitives",
        "Avalonia.Controls.Presenters",
    };

    public string Id => "builtin.components";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var compilation = context.Compilation;
        var types = new WellKnownTypes(compilation);
        var components = new List<ComponentKnowledge>();
        foreach (var export in context.Exports.Components)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var type = export.Type;
            if (!SymbolIds.TryOf(type, compilation, out var id))
            {
                continue;
            }

            components.Add(new ComponentKnowledge
            {
                Id = id,
                Name = type.Name,
                Kind = export.Kind,
                Category = export.Category,
                Group = export.Group,
                Namespace = type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString(),
                Summary = DocComments.Summary(type, context.ReferenceDocs),
                BaseTypes = BaseTypes(type, types.Control, compilation),
                NameConflicts = NameConflicts(type, compilation),
            });
        }

        components.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));
        knowledge.Document.Components.AddRange(components);
    }

    /// <summary>The knowledge manifest only describes public API: the type and all its containing types must be public.</summary>
    internal static bool IsPublicApi(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? current = type; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility != Accessibility.Public)
            {
                return false;
            }
        }

        return true;
    }

    internal static IEnumerable<INamedTypeSymbol> AllTypes(INamespaceSymbol ns)
    {
        foreach (var member in ns.GetMembers())
        {
            if (member is INamespaceSymbol child)
            {
                foreach (var type in AllTypes(child))
                {
                    yield return type;
                }
            }
            else if (member is INamedTypeSymbol type)
            {
                foreach (var nested in WithNested(type))
                {
                    yield return nested;
                }
            }
        }
    }

    private static IEnumerable<INamedTypeSymbol> WithNested(INamedTypeSymbol type)
    {
        yield return type;
        foreach (var member in type.GetTypeMembers())
        {
            foreach (var nested in WithNested(member))
            {
                yield return nested;
            }
        }
    }

    /// <summary>
    /// From the direct base type upwards: up to and including <c>Avalonia.Controls.Control</c>, or, for types that do
    /// not derive from it, up to but excluding <c>object</c>. Stops at an unresolved (error) base type.
    /// </summary>
    private static List<string> BaseTypes(INamedTypeSymbol type, INamedTypeSymbol? control, Compilation compilation)
    {
        var result = new List<string>();
        for (var current = type.BaseType; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            if (!SymbolIds.TryOf(current, compilation, out var id))
            {
                break;
            }

            result.Add(id);
            if (control is not null && SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, control))
            {
                break;
            }
        }

        return result;
    }

    private static List<string> NameConflicts(INamedTypeSymbol type, Compilation compilation)
    {
        var conflicts = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var ns in ConflictNamespaces)
        {
            foreach (var candidate in compilation.GetTypesByMetadataName(ns + "." + type.MetadataName))
            {
                if (candidate.DeclaredAccessibility == Accessibility.Public
                    && !SymbolEqualityComparer.Default.Equals(candidate.ContainingAssembly, compilation.Assembly)
                    && candidate.GetDocumentationCommentId() is { } id)
                {
                    conflicts.Add(id);
                }
            }
        }

        return conflicts.ToList();
    }
}
