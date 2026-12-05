using System.Xml.Linq;
using AtomUI.Tools.Agent.Extraction.Symbols;
using AtomUI.Tools.Agent.Extraction.Themes;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Contributors;

internal sealed class ThemeDefaultsContributor : IKnowledgeContributor
{
    public string Id => "builtin.theme-defaults";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var providers = context.Theme.Providers.Where(provider => provider.Type(ThemeContract.TokenExtension) is not null).ToArray();
        if (providers.Length == 0)
        {
            return;
        }

        foreach (var theme in context.AxamlThemes)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (!SymbolIds.TryOf(theme.Target, context.Compilation, out var id) || knowledge.FindComponent(id) is not { } component)
            {
                continue;
            }

            AppendSetters(context, providers, theme, component, theme.Element, condition: null, includeValue: true);
            foreach (var style in theme.Element.Elements().Where(context.Axaml.IsStyle))
            {
                // Nested styles can target a template part. Only relative selectors that still address the owner are eligible.
                AppendOwnerStyles(context, providers, theme, component, style, direct: true);
            }
        }
    }

    private static void AppendOwnerStyles(KnowledgeContext context, ThemeProvider[] providers, AxamlTheme theme,
        ComponentKnowledge component, XElement style, bool direct)
    {
        var selector = ((string?)style.Attribute("Selector"))?.Trim();
        if (selector is null || !IsOwnerSelector(selector))
        {
            return;
        }

        var condition = direct ? PropertyCondition(selector, theme.Target) : null;
        AppendSetters(context, providers, theme, component, style, condition, includeValue: condition is not null);
        foreach (var nested in style.Elements().Where(context.Axaml.IsStyle))
        {
            AppendOwnerStyles(context, providers, theme, component, nested, direct: false);
        }
    }

    private static void AppendSetters(KnowledgeContext context, ThemeProvider[] providers, AxamlTheme theme,
        ComponentKnowledge component, XElement node, string? condition, bool includeValue)
    {
        foreach (var setter in node.Elements().Where(context.Axaml.IsSetter))
        {
            if (FindProperty(context, theme, component, setter) is not { } property)
            {
                continue;
            }

            var result = new DefaultValueKnowledge { Source = "theme", Condition = condition };
            if (includeValue && (string?)setter.Attribute("Value") is { } raw)
            {
                var value = raw.Trim();
                if (AxamlThemeReader.TryMarkup(value, out var name, out var argument))
                {
                    result.TokenRef = TokenReference(context.Axaml, providers, setter, name, argument);
                }
                else if (!value.StartsWith('{'))
                {
                    result.Value = value;
                }
            }

            property.Defaults.Add(result);
        }
    }

    private static PropertyKnowledge? FindProperty(KnowledgeContext context, AxamlTheme theme, ComponentKnowledge component, XElement setter)
    {
        var propertyName = ((string?)setter.Attribute("Property"))?.Trim();
        if (string.IsNullOrEmpty(propertyName))
        {
            return null;
        }

        var separator = propertyName.LastIndexOf('.');
        if (separator < 0)
        {
            return component.Properties.FirstOrDefault(p => p.Name == propertyName);
        }

        var owner = context.Axaml.ResolveName(setter, propertyName[..separator].TrimStart('('));
        if (owner is null || WellKnownTypes.FindBase(theme.Target, owner) is null)
        {
            return null;
        }

        var member = propertyName[(separator + 1)..].TrimEnd(')');
        foreach (var candidate in TypeChain.Of(owner))
        {
            if (!candidate.GetMembers(member).Any() && !candidate.GetMembers(member + "Property").Any())
            {
                continue;
            }

            return SymbolIds.TryOf(candidate, context.Compilation, out var id)
                ? component.Properties.FirstOrDefault(p => p.Name == member && p.DeclaredBy == id) : null;
        }

        return null;
    }

    private static string? TokenReference(AxamlThemeReader axaml, ThemeProvider[] providers, XElement setter, string name, string argument)
    {
        var parts = argument.Split('=', 2, StringSplitOptions.TrimEntries);
        var member = parts[^1].Trim('\'', '"');
        foreach (var extension in axaml.MarkupTypes(setter, name))
        {
            foreach (var provider in providers)
            {
                if (provider.TokenEnum(extension) is { } tokenEnum
                    && (parts.Length == 1 || IsTokenProperty(extension, parts[0], tokenEnum))
                    && TokenCatalog.EnumMembers(tokenEnum).Any(field => field.Name == member))
                {
                    return $"{tokenEnum.Name}.{member}";
                }
            }
        }

        return null;
    }

    private static bool IsTokenProperty(INamedTypeSymbol type, string name, INamedTypeSymbol tokenEnum)
    {
        var property = TypeChain.Of(type).SelectMany(t => t.GetMembers(name)).OfType<IPropertySymbol>().FirstOrDefault();
        return property is { IsStatic: false, SetMethod.DeclaredAccessibility: Accessibility.Public }
            && SymbolEqualityComparer.Default.Equals(property.Type, tokenEnum);
    }

    private static string? PropertyCondition(string selector, INamedTypeSymbol target)
    {
        if (!selector.StartsWith("^[", StringComparison.Ordinal) || selector[^1] != ']' || selector[2..^1].Contains(']'))
        {
            return null;
        }

        var parts = selector[2..^1].Split('=', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0 ||
            !TypeChain.Of(target).Any(type => type.GetMembers(parts[0]).Any() || type.GetMembers(parts[0] + "Property").Any()))
        {
            return null;
        }

        return $"[{parts[0]}={parts[1]}]";
    }

    private static bool IsOwnerSelector(string selector)
    {
        if (!selector.StartsWith('^'))
        {
            return false;
        }

        var bracket = false;
        foreach (var ch in selector.AsSpan()[1..])
        {
            if (ch == '[')
            {
                bracket = true;
            }
            else if (ch == ']')
            {
                bracket = false;
            }
            else if (!bracket && (char.IsWhiteSpace(ch) || ch is '/' or '>' or ',' or '+' or '~' or '(' or '^'))
            {
                return false;
            }
        }

        return !bracket;
    }
}
