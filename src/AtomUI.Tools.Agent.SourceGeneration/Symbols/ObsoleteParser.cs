using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>
/// Reads <c>[Obsolete]</c> into <see cref="ObsoleteKnowledge"/>. The message formats fixed by the code conventions,
/// <c>Use {replacement} instead.</c> and <c>Removed in {version}; use {replacement} instead.</c>, yield the replacement
/// as written; any other message has no replacement.
/// </summary>
internal static class ObsoleteParser
{
    public const string ObsoleteAttributeName = "System.ObsoleteAttribute";

    private static readonly Regex[] ReplacementPatterns =
    {
        new Regex(@"^Use (.+) instead\.$", RegexOptions.CultureInvariant),
        new Regex(@"^Removed in \S+; use (.+) instead\.$", RegexOptions.CultureInvariant),
    };

    public static ObsoleteKnowledge Parse(AttributeData attribute)
    {
        if (attribute is null)
        {
            throw new ArgumentNullException(nameof(attribute));
        }

        var message = attribute.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as string ?? "" : "";
        return new ObsoleteKnowledge { Message = message, Replacement = ParseReplacement(message) };
    }

    /// <summary>The replacement named by a conventional message; <c>null</c> when the message does not follow the format.</summary>
    public static string? ParseReplacement(string message)
    {
        foreach (var pattern in ReplacementPatterns)
        {
            var match = pattern.Match(message);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
        }

        return null;
    }

    /// <summary>The symbol's <c>[Obsolete]</c>, or <c>null</c>.</summary>
    public static ObsoleteKnowledge? Read(ISymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass is { } type
                && string.Equals(type.ToDisplayString(), ObsoleteAttributeName, StringComparison.Ordinal))
            {
                return Parse(attribute);
            }
        }

        return null;
    }
}
