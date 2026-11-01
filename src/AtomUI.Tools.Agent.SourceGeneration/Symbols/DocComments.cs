using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>Reads XML documentation comments as single-line plain text.</summary>
internal static class DocComments
{
    private const int MaxInheritDepth = 16;

    /// <summary>
    /// Returns the symbol's <c>&lt;summary&gt;</c> as plain text with whitespace collapsed to single spaces and trimmed;
    /// <c>null</c> when the symbol has no summary or the summary is blank.
    /// </summary>
    public static string? Summary(ISymbol symbol) => Summary(symbol, null);

    /// <summary>
    /// <see cref="Summary(ISymbol)"/> that falls back to <paramref name="index"/> (looked up by the unversioned ID of the
    /// symbol's original definition) when the symbol carries no XML of its own, and resolves <c>&lt;inheritdoc/&gt;</c>:
    /// the <c>cref</c> target when present, otherwise the overridden member, then the implemented interface members. An
    /// override without any documentation (own or indexed) inherits the overridden member's, as the inherited Avalonia
    /// documentation does.
    /// </summary>
    public static string? Summary(ISymbol symbol, XmlDocIndex? index)
    {
        if (symbol is null)
        {
            throw new ArgumentNullException(nameof(symbol));
        }

        var element = ResolveSummary(symbol, index, new HashSet<string>(StringComparer.Ordinal), 0);
        return element is null ? null : Render(element);
    }

    private static XElement? ResolveSummary(ISymbol symbol, XmlDocIndex? index, HashSet<string> visited, int depth)
    {
        if (depth > MaxInheritDepth)
        {
            return null;
        }

        var key = symbol.OriginalDefinition.GetDocumentationCommentId();
        if (key is null || !visited.Add(key))
        {
            return null;
        }

        var member = OwnDocumentation(symbol) ?? index?.Find(key);
        if (member is null)
        {
            return Overridden(symbol) is { } overridden ? ResolveSummary(overridden, index, visited, depth + 1) : null;
        }

        var summary = SummaryOf(member);
        if (summary is not null)
        {
            return summary;
        }

        var inheritdoc = member.Element("inheritdoc");
        if (inheritdoc is null)
        {
            return null;
        }

        var cref = (string?)inheritdoc.Attribute("cref");
        if (!string.IsNullOrEmpty(cref))
        {
            return ResolveCref(cref!, index, visited, depth + 1);
        }

        foreach (var candidate in InheritCandidates(symbol))
        {
            var inherited = ResolveSummary(candidate, index, visited, depth + 1);
            if (inherited is not null)
            {
                return inherited;
            }
        }

        return null;
    }

    private static XElement? ResolveCref(string cref, XmlDocIndex? index, HashSet<string> visited, int depth)
    {
        if (depth > MaxInheritDepth)
        {
            return null;
        }

        var compilation = index?.Compilation;
        var target = compilation is null ? null : DocumentationCommentId.GetFirstSymbolForDeclarationId(cref, compilation);
        if (target is not null)
        {
            return ResolveSummary(target, index, visited, depth);
        }

        // The target is not visible as a symbol (e.g. internal to a referenced assembly): follow the indexed XML only.
        if (!visited.Add(cref))
        {
            return null;
        }

        var member = index?.Find(cref);
        if (member is null)
        {
            return null;
        }

        var summary = SummaryOf(member);
        if (summary is not null)
        {
            return summary;
        }

        var next = (string?)member.Element("inheritdoc")?.Attribute("cref");
        return string.IsNullOrEmpty(next) ? null : ResolveCref(next!, index, visited, depth + 1);
    }

    /// <summary>The overridden member (or base type), then the interface members the symbol implements.</summary>
    private static IEnumerable<ISymbol> InheritCandidates(ISymbol symbol)
    {
        if (Overridden(symbol) is { } overridden)
        {
            yield return overridden;
        }
        else if (symbol is INamedTypeSymbol { BaseType: { } baseType })
        {
            yield return baseType;
        }

        if (symbol is INamedTypeSymbol type)
        {
            foreach (var implemented in type.Interfaces)
            {
                yield return implemented;
            }

            yield break;
        }

        var containingType = symbol.ContainingType;
        if (containingType is null)
        {
            yield break;
        }

        foreach (var explicitImplementation in ExplicitImplementations(symbol))
        {
            yield return explicitImplementation;
        }

        foreach (var implemented in containingType.AllInterfaces)
        {
            foreach (var interfaceMember in implemented.GetMembers(symbol.Name))
            {
                var implementation = containingType.FindImplementationForInterfaceMember(interfaceMember);
                if (SymbolEqualityComparer.Default.Equals(implementation, symbol))
                {
                    yield return interfaceMember;
                }
            }
        }
    }

    /// <summary>The member a property, method or event overrides; <c>null</c> otherwise.</summary>
    private static ISymbol? Overridden(ISymbol symbol)
        => symbol switch
        {
            IPropertySymbol property => property.OverriddenProperty,
            IMethodSymbol method => method.OverriddenMethod,
            IEventSymbol @event => @event.OverriddenEvent,
            _ => null,
        };

    private static IEnumerable<ISymbol> ExplicitImplementations(ISymbol symbol)
        => symbol switch
        {
            IPropertySymbol property => property.ExplicitInterfaceImplementations,
            IMethodSymbol method => method.ExplicitInterfaceImplementations,
            IEventSymbol @event => @event.ExplicitInterfaceImplementations,
            _ => Enumerable.Empty<ISymbol>(),
        };

    /// <summary>The symbol's own documentation XML as a <c>&lt;member&gt;</c>-like element; <c>null</c> when absent or malformed.</summary>
    internal static XElement? OwnDocumentation(ISymbol symbol)
    {
        var xml = symbol.GetDocumentationCommentXml(expandIncludes: false);
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        try
        {
            return XElement.Parse(xml, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static XElement? SummaryOf(XElement member)
    {
        var element = string.Equals(member.Name.LocalName, "summary", StringComparison.Ordinal)
            ? member
            : member.Element("summary");
        return element is null || Render(element) is null ? null : element;
    }

    private static string? Render(XElement element)
    {
        var builder = new StringBuilder();
        AppendNodes(element, builder);
        var text = CollapseWhitespace(builder.ToString());
        return text.Length == 0 ? null : text;
    }

    private static void AppendNodes(XElement element, StringBuilder builder)
    {
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text:
                    builder.Append(text.Value);
                    break;
                case XElement child:
                    AppendElement(child, builder);
                    break;
            }
        }
    }

    private static void AppendElement(XElement element, StringBuilder builder)
    {
        switch (element.Name.LocalName)
        {
            case "see":
            case "seealso":
                AppendReference(element, builder);
                break;
            case "paramref":
            case "typeparamref":
                builder.Append((string?)element.Attribute("name") ?? "");
                break;
            case "para":
            case "br":
                builder.Append(' ');
                AppendNodes(element, builder);
                builder.Append(' ');
                break;
            default:
                AppendNodes(element, builder);
                break;
        }
    }

    private static void AppendReference(XElement element, StringBuilder builder)
    {
        if (!string.IsNullOrWhiteSpace(element.Value))
        {
            AppendNodes(element, builder);
            return;
        }

        var cref = (string?)element.Attribute("cref");
        if (!string.IsNullOrEmpty(cref))
        {
            builder.Append(ShortName(cref!));
            return;
        }

        var langword = (string?)element.Attribute("langword");
        if (!string.IsNullOrEmpty(langword))
        {
            builder.Append(langword);
            return;
        }

        builder.Append((string?)element.Attribute("href") ?? "");
    }

    /// <summary>Renders a cref (<c>T:X.Y</c>, <c>M:X.Y.Run(System.Int32)</c>, <c>X.Y</c>) as its last name segment.</summary>
    private static string ShortName(string cref)
    {
        var name = cref;
        if (name.Length > 1 && name[1] == ':')
        {
            name = name.Substring(2);
        }

        var parameters = name.IndexOf('(');
        if (parameters >= 0)
        {
            name = name.Substring(0, parameters);
        }

        var generic = name.IndexOfAny(new[] { '{', '<' });
        if (generic >= 0)
        {
            name = name.Substring(0, generic);
        }

        var dot = name.LastIndexOf('.');
        if (dot >= 0)
        {
            name = name.Substring(dot + 1);
        }

        var arity = name.IndexOf('`');
        if (arity >= 0)
        {
            name = name.Substring(0, arity);
        }

        return name;
    }

    private static string CollapseWhitespace(string text)
    {
        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }
}
