using AtomUI.Tools.Agent.Extraction.Symbols;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;
using System.Text;

namespace AtomUI.Tools.Agent.Extraction.Contributors;

internal sealed class SemanticPartContributor : IKnowledgeContributor
{
    public string Id => "builtin.semantic-parts";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var roles = context.Theme.Providers.Select(provider => provider.Type(ThemeContract.SemanticPart)).OfType<INamedTypeSymbol>().ToArray();
        if (roles.Length == 0)
        {
            return;
        }

        var style = context.Compilation.GetTypeByMetadataName("Avalonia.Styling.Style");
        var styles = context.OwnTypes.Where(type => IsPublicStyle(type, style)).ToLookup(type => type.Name, StringComparer.Ordinal);
        foreach (var component in knowledge.Document.Components)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var type = TypeChain.FindSourceType(component.Id, context.Compilation);
            if (type is null)
            {
                continue;
            }

            var parts = type.GetAttributes().Where(attribute => roles.Any(role => WellKnownTypes.Is(attribute, role)))
                .Select(attribute => ReadPart(context.Compilation, type, attribute, styles)).OfType<SemanticPartKnowledge>();
            component.SemanticParts.AddRange(parts.OrderBy(part => part.Name, StringComparer.Ordinal));
        }
    }

    private static SemanticPartKnowledge? ReadPart(Compilation compilation, INamedTypeSymbol component,
        AttributeData attribute, ILookup<string, INamedTypeSymbol> styles)
    {
        var name = attribute.ConstructorArguments.FirstOrDefault(a => a.Value is string).Value as string
            ?? Named("Name").Value as string;
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var entries = styles[$"{component.Name}{PascalCase(name)}Style"].ToArray();
        return new SemanticPartKnowledge
        {
            Name = name,
            StyleType = entries.Length == 1 && SymbolIds.TryOf(entries[0], compilation, out var styleId) ? styleId : null,
            SelectorClass = Named("SelectorClass").Value as string,
            ContractType = Named("ContractType").Value is ITypeSymbol contract && SymbolIds.TryOf(contract, compilation, out var contractId) ? contractId : null,
            Cardinality = ThemeContract.EnumName(Named("Cardinality")) switch
            {
                "Single" => "single", "Optional" => "optional", "Multiple" => "multiple", _ => null,
            },
            Customization = ThemeContract.EnumName(Named("Customization")) switch
            {
                "Root" => "root", "Selector" => "selector", "SelectorAndTheme" => "selector-and-theme", _ => null,
            },
            CrossVisualRoot = Named("CrossVisualRoot").Value is true,
            RuntimeCreated = Named("RuntimeCreated").Value is true,
            Since = Named("Since").Value as string,
        };

        TypedConstant Named(string key) => attribute.NamedArguments.FirstOrDefault(a => a.Key == key).Value;
    }

    private static bool IsPublicStyle(INamedTypeSymbol type, INamedTypeSymbol? style)
        => type.TypeKind == TypeKind.Class && ComponentContributor.IsPublicApi(type)
            && WellKnownTypes.FindBase(type.BaseType, style) is not null;

    private static string PascalCase(string part)
    {
        var name = new StringBuilder(part.Length);
        var capital = true;
        foreach (var c in part)
        {
            if (!char.IsLetterOrDigit(c))
            {
                capital = true;
                continue;
            }

            name.Append(capital ? char.ToUpperInvariant(c) : c);
            capital = false;
        }

        return name.ToString();
    }
}
