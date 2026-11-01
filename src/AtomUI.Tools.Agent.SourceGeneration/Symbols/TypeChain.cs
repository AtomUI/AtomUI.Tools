using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>
/// The member-walk order shared by the member contributors: the component first, then its base types nearest to
/// farthest; within one declaring type members are sorted by name (ordinal) by the caller, and a member already seen
/// on a nearer type wins.
/// </summary>
internal static class TypeChain
{
    /// <summary>The component followed by its base types; stops before an unresolved base.</summary>
    public static List<INamedTypeSymbol> Of(INamedTypeSymbol component)
    {
        var chain = new List<INamedTypeSymbol>();
        for (var current = component; current is not null && current.TypeKind != TypeKind.Error; current = current.BaseType)
        {
            chain.Add(current);
        }

        return chain;
    }

    /// <summary><c>true</c> when the type is declared in the compilation's own assembly.</summary>
    public static bool IsSource(INamedTypeSymbol type, Compilation compilation)
        => SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly);

    /// <summary>The source type with the given documentation comment ID (versionless or not); <c>null</c> when absent.</summary>
    public static INamedTypeSymbol? FindSourceType(string id, Compilation compilation)
        => DocumentationCommentId.GetSymbolsForDeclarationId(id, compilation)
                                 .OfType<INamedTypeSymbol>()
                                 .FirstOrDefault(t => IsSource(t, compilation));
}
