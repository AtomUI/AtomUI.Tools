using System.Xml.Linq;
using AtomUI.Tools.Agent.Extraction.Symbols;
using AtomUI.Tools.Agent.Extraction.Themes;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Contributors;

internal sealed class AbstractTemplateContributor : IKnowledgeContributor
{
    internal const int MaxDepth = 16;
    internal const int MaxNodes = 256;

    public string Id => "builtin.abstract-template";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        foreach (var group in context.AxamlThemes.Where(t => t.IsDefault).GroupBy(t => t.Target, SymbolEqualityComparer.Default))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (group.Key is not INamedTypeSymbol target || !SymbolIds.TryOf(target, context.Compilation, out var id)
                || knowledge.FindComponent(id) is not { } component)
            {
                continue;
            }

            var candidates = group.ToArray();
            if (candidates.Length != 1)
            {
                throw new InvalidDataException($"Multiple default ControlThemes for '{target}': {string.Join(", ", candidates.Select(t => t.Location))}.");
            }

            var theme = candidates[0];
            var template = theme.Element.Elements().Where(context.Axaml.IsSetter)
                .Where(setter => (string?)setter.Attribute("Property") == "Template")
                .SelectMany(setter => setter.Descendants().Where(context.Axaml.IsTemplate)).FirstOrDefault();
            if (template is null)
            {
                continue;
            }

            var budget = MaxNodes;
            var content = Children(context.Axaml, template).FirstOrDefault();
            if (content.Element is { } element)
            {
                component.AbstractTemplate = new AbstractTemplateKnowledge
                {
                    Theme = theme.Key,
                    Root = ReadNode(context, element, content.Type, 1, ref budget),
                };
            }
        }
    }

    private static TemplateNodeKnowledge ReadNode(KnowledgeContext context, XElement element, INamedTypeSymbol type, int depth, ref int budget)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        budget--;
        var name = (string?)element.Attribute(AxamlThemeReader.Xaml + "Name") ?? (string?)element.Attribute("Name");
        var node = new TemplateNodeKnowledge
        {
            Type = SymbolIds.Of(type, context.Compilation),
            Name = name,
            Stability = name is null ? null : "internal-observable",
        };

        foreach (var child in Children(context.Axaml, element))
        {
            if (depth >= MaxDepth || budget <= 0)
            {
                node.Truncated = true;
                break;
            }

            node.Children.Add(ReadNode(context, child.Element, child.Type, depth + 1, ref budget));
        }

        return node;
    }

    private static IEnumerable<(XElement Element, INamedTypeSymbol Type)> Children(AxamlThemeReader reader, XElement container)
    {
        foreach (var element in container.Elements())
        {
            if (reader.TemplateNode(element) is { } type)
            {
                yield return (element, type);
            }
            else if (IsContentProperty(element.Name.LocalName))
            {
                foreach (var child in Children(reader, element))
                {
                    yield return child;
                }
            }
        }
    }

    private static bool IsContentProperty(string name)
    {
        var separator = name.IndexOf('.');
        return separator >= 0 && name[(separator + 1)..] is "Child" or "Children" or "Content" or "Items";
    }
}
