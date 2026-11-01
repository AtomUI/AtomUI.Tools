using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Contributors;

/// <summary>
/// Template parts (K23, K27): <c>[TemplatePart(name, type)]</c> of the component and its base chain, sorted by name, a name
/// declared nearer wins; within one type (e.g. across partial declarations) the ordinal-smallest type id wins. Always <c>internal-observable</c>: they explain structure and are not a customization contract.
/// </summary>
internal sealed class TemplatePartContributor : IKnowledgeContributor
{
    public const string InternalObservable = "internal-observable";

    public string Id => "builtin.templateparts";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var compilation = context.Compilation;
        var types = new WellKnownTypes(compilation);
        if (types.TemplatePartAttribute is null)
        {
            return;
        }

        foreach (var component in knowledge.Document.Components)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (TypeChain.FindSourceType(component.Id, compilation) is not { } type)
            {
                continue;
            }

            var parts = new Dictionary<string, TemplatePartKnowledge>(StringComparer.Ordinal);
            foreach (var chainType in TypeChain.Of(type))
            {
                var declared = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var attribute in chainType.GetAttributes())
                {
                    if (WellKnownTypes.Is(attribute, types.TemplatePartAttribute)
                        && attribute.ConstructorArguments.Length >= 2
                        && attribute.ConstructorArguments[0].Value is string name
                        && attribute.ConstructorArguments[1].Value is ITypeSymbol partType
                        && SymbolIds.TryOf(partType, compilation, out var typeId)
                        && (!declared.TryGetValue(name, out var existing) || string.CompareOrdinal(typeId, existing) < 0))
                    {
                        declared[name] = typeId;
                    }
                }

                foreach (var part in declared)
                {
                    if (!parts.ContainsKey(part.Key))
                    {
                        parts.Add(part.Key, new TemplatePartKnowledge { Name = part.Key, Type = part.Value, Stability = InternalObservable });
                    }
                }
            }

            component.TemplateParts.AddRange(parts.Values.OrderBy(p => p.Name, StringComparer.Ordinal));
        }
    }
}
