using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>Type references as written in the knowledge manifest: fully qualified, <c>List&lt;T&gt;</c> generics, <c>?</c> for nullable.</summary>
internal static class TypeNames
{
    private static readonly SymbolDisplayFormat Format = new SymbolDisplayFormat(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes
                              | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>E.g. <c>Avalonia.Media.IBrush?</c>, <c>System.Func&lt;object, bool&gt;?</c>, <c>int?</c>.</summary>
    public static string Display(ITypeSymbol type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }

        return type.ToDisplayString(Format);
    }

    /// <summary><c>true</c> when the type or any type it is built from is unresolved (an error type).</summary>
    public static bool ContainsError(ITypeSymbol type)
        => type switch
        {
            { TypeKind: TypeKind.Error } => true,
            IArrayTypeSymbol array => ContainsError(array.ElementType),
            IPointerTypeSymbol pointer => ContainsError(pointer.PointedAtType),
            INamedTypeSymbol named => named.TypeArguments.Any(ContainsError),
            _ => false,
        };
}
