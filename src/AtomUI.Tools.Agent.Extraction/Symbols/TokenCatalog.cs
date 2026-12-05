using AtomUI.Tools.Agent.Extraction.Contributors;
using AtomUI.Tools.Agent.Extraction.Rules;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Symbols;

internal sealed class TokenCatalog
{
    private readonly List<(string? ComponentId, ControlTokensKnowledge Tokens)> _sets = [];
    private readonly List<GlobalTokenKnowledge> _global = [];
    private readonly List<Diagnostic> _diagnostics = [];

    public IReadOnlyList<(string? ComponentId, ControlTokensKnowledge Tokens)> Sets => _sets;
    public IReadOnlyList<GlobalTokenKnowledge> Global => _global;
    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    public static TokenCatalog Read(KnowledgeContext context)
    {
        var catalog = new TokenCatalog();
        if (!context.Theme.Providers.Any(provider => provider.Type(ThemeContract.ControlToken) is not null))
        {
            return catalog;
        }

        var types = context.OwnTypes;
        var byName = types.ToLookup(t => t.Name, StringComparer.Ordinal);
        foreach (var provider in context.Theme.Providers)
        {
            var root = provider.Type(ThemeContract.TokenRoot);
            foreach (var type in types)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                if (WellKnownTypes.Has(type, provider.Type(ThemeContract.ControlToken)) && ComponentContributor.IsPublicApi(type))
                {
                    catalog.ReadSet(context, provider, type, root, byName);
                }

                if (WellKnownTypes.Has(type, provider.Type(ThemeContract.GlobalToken)) && ComponentContributor.IsPublicApi(type))
                {
                    catalog.ReadGlobal(context, provider, type, root);
                }
            }
        }

        return catalog;
    }

    private void ReadSet(KnowledgeContext context, ThemeProvider provider, INamedTypeSymbol symbol, INamedTypeSymbol? root,
        ILookup<string, INamedTypeSymbol> byName)
    {
        if (!SymbolIds.TryOf(symbol, context.Compilation, out var id))
        {
            return;
        }

        var location = symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None;
        var componentName = symbol.Name.EndsWith("Token", StringComparison.Ordinal) ? symbol.Name[..^"Token".Length] : "";
        var matches = byName[componentName].Where(type => ComponentContributor.IsPublicApi(type) &&
            (context.Exports.FindComponent(type) is not null || WellKnownTypes.FindBase(type, context.Types.Control) is not null)).ToArray();
        var component = matches.Length == 1 ? matches[0] : null;
        if (component is null)
        {
            _diagnostics.Add(Diagnostic.Create(AgentDiagnostics.OrphanTokenSet, location, id, symbol.ContainingAssembly.Name));
        }

        var set = new ControlTokensKnowledge
        {
            Id = id,
            Identity = component?.Name,
            Tokens = Properties(symbol, root).Where(p => !TypeNames.ContainsError(p.Type)).Select(p => new TokenKnowledge
            {
                Name = p.Name,
                Type = TypeNames.Display(p.Type),
                Summary = DocComments.Summary(p, context.ReferenceDocs),
            }).OrderBy(t => t.Name, StringComparer.Ordinal).ToList(),
        };

        var extensionName = componentName.Length > 0 ? $"{componentName}TokenResourceExtension" : null;
        // The extension can be generated in a different namespace, but it must belong to the Token set's assembly.
        var extensions = extensionName is null ? [] : byName[extensionName]
            .Select(t => (Type: t, Enum: provider.TokenEnum(t))).Where(pair => pair.Enum is not null).ToArray();
        if (extensions.Length != 1)
        {
            _diagnostics.Add(Diagnostic.Create(AgentDiagnostics.InvalidTokenEntry, location, id,
                $"expected one '{extensionName ?? "<component>TokenResourceExtension"}' with a mapped reference enum"));
        }
        else
        {
            var reference = extensions[0];
            var names = EnumMembers(reference.Enum!).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
            var missing = set.Tokens.Select(t => t.Name).Where(name => !names.Contains(name)).ToArray();
            if (missing.Length > 0)
            {
                _diagnostics.Add(Diagnostic.Create(AgentDiagnostics.InvalidTokenEntry, location, id,
                    $"reference enum '{reference.Enum}' lacks {string.Join(", ", missing)}"));
            }
            else if (SymbolIds.TryOf(reference.Enum!, context.Compilation, out var referenceId))
            {
                set.KindType = referenceId;
            }
        }

        if (component is null)
        {
            _sets.Add((null, set));
        }
        else if (context.Exports.FindComponent(component) is not null
                 && SymbolIds.TryOf(component, context.Compilation, out var componentId))
        {
            _sets.Add((componentId, set));
        }
    }

    private void ReadGlobal(KnowledgeContext context, ThemeProvider provider, INamedTypeSymbol type, INamedTypeSymbol? root)
    {
        foreach (var property in Properties(type, root))
        {
            var layer = property.GetAttributes().FirstOrDefault(a => WellKnownTypes.Is(a, provider.Type(ThemeContract.TokenLayer)));
            if (layer is null || TypeNames.ContainsError(property.Type))
            {
                continue;
            }

            var name = ThemeContract.EnumName(layer.ConstructorArguments.FirstOrDefault());
            if (name is not ("Seed" or "Map" or "Alias"))
            {
                var location = layer.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? Location.None;
                _diagnostics.Add(Diagnostic.Create(AgentDiagnostics.InvalidThemeShape, location, type.ContainingAssembly.Identity.ToString(),
                    $"Token '{property.Name}' does not have a Seed, Map or Alias layer"));
                continue;
            }

            _global.Add(new GlobalTokenKnowledge
            {
                Name = property.Name, Type = TypeNames.Display(property.Type),
                Layer = name.ToLowerInvariant(), Summary = DocComments.Summary(property, context.ReferenceDocs),
            });
        }
    }

    public static IEnumerable<IFieldSymbol> EnumMembers(INamedTypeSymbol type)
        => type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue);

    private static IEnumerable<IPropertySymbol> Properties(INamedTypeSymbol type, INamedTypeSymbol? root)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return TypeChain.Of(type).TakeWhile(t => !SymbolEqualityComparer.Default.Equals(t.OriginalDefinition, root))
            .SelectMany(t => t.GetMembers().OfType<IPropertySymbol>())
            .Where(p => !p.IsStatic && !p.IsIndexer && p.DeclaredAccessibility == Accessibility.Public && seen.Add(p.Name));
    }
}
