using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>Knowledge identifiers: .NET documentation comment IDs, versioned when declared outside the compilation.</summary>
internal static class SymbolIds
{
    /// <summary>
    /// Returns the documentation comment ID of the symbol's definition. Symbols declared in another assembly get
    /// <c>@&lt;Major.Minor.Build&gt;</c> of their containing assembly appended, e.g. <c>T:Avalonia.Controls.Button@12.1.4</c>.
    /// Throws for symbols without a usable ID; contributors use <see cref="TryOf"/>.
    /// </summary>
    public static string Of(ISymbol symbol, Compilation compilation)
    {
        if (symbol is null)
        {
            throw new ArgumentNullException(nameof(symbol));
        }

        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }

        return TryOf(symbol, compilation, out var id)
            ? id
            : throw new ArgumentException($"Symbol '{symbol.ToDisplayString()}' has no documentation comment ID.", nameof(symbol));
    }

    /// <summary>
    /// <see cref="Of"/> that fails instead of throwing for error (unresolved) symbols and symbols without a documentation
    /// comment ID, which occur while code is being edited in the IDE.
    /// </summary>
    public static bool TryOf(ISymbol symbol, Compilation compilation, out string id)
    {
        if (!TryDocId(symbol, out id))
        {
            return false;
        }

        var assembly = symbol.OriginalDefinition.ContainingAssembly;
        if (assembly is not null && !SymbolEqualityComparer.Default.Equals(assembly, compilation.Assembly))
        {
            id = id + "@" + FormatVersion(assembly.Identity.Version);
        }

        return true;
    }

    /// <summary>
    /// The unversioned documentation comment ID of the symbol's definition (used for member <c>id</c>s, which identify the
    /// member independently of the assembly version); fails for error symbols and symbols without an ID.
    /// </summary>
    public static bool TryDocId(ISymbol symbol, out string id)
    {
        id = "";
        if (symbol is null)
        {
            return false;
        }

        var definition = symbol.OriginalDefinition;
        if (definition.Kind == SymbolKind.ErrorType || definition is ITypeSymbol { TypeKind: TypeKind.Error })
        {
            return false;
        }

        var value = definition.GetDocumentationCommentId();
        if (value is null || value.Length < 3 || value[1] != ':' || value[0] == '!')
        {
            return false;
        }

        id = value;
        return true;
    }

    /// <summary>Formats an assembly version as <c>Major.Minor.Build</c>.</summary>
    public static string FormatVersion(Version version)
    {
        if (version is null)
        {
            throw new ArgumentNullException(nameof(version));
        }

        return $"{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}";
    }
}
