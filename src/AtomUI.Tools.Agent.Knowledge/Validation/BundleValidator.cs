namespace AtomUI.Tools.Agent.Knowledge;

/// <summary>Validates identities, references and localized content in a product knowledge bundle.</summary>
public static class BundleValidator
{
    public static IReadOnlyList<string> Validate(BundleDocument bundle)
    {
        if (bundle is null)
        {
            throw new ArgumentNullException(nameof(bundle));
        }

        return new Validation(bundle).Run();
    }

    private sealed class Validation
    {
        private readonly BundleDocument _bundle;
        private readonly List<string> _diagnostics = [];
        private readonly HashSet<string> _languages;
        private readonly HashSet<string> _assemblies;
        private readonly HashSet<string> _components;
        private readonly HashSet<string> _references;
        private readonly HashSet<string> _rules;
        private readonly HashSet<string> _examples;
        private readonly HashSet<string> _variants;

        public Validation(BundleDocument bundle)
        {
            _bundle = bundle;
            _languages = new HashSet<string>(bundle.Product.Languages, StringComparer.Ordinal);
            _assemblies = Ids(bundle.Assemblies.Select(a => a.Name), "assemblies");
            _components = Ids(bundle.Components.Select(c => c.Id), "components");
            _rules = Ids(bundle.Rules.Select(r => r.Id), "rules");
            _examples = Ids(bundle.Examples.Select(e => e.Id), "examples");
            _variants = Ids(bundle.TokenVariants.Select(v => v.Id), "tokenVariants");

            var types = Ids(bundle.DataTypes.Select(d => d.Id), "dataTypes");
            var enums = Ids(bundle.Enums.Select(e => e.Id), "enums");
            foreach (var duplicate in _components.Intersect(types).Concat(_components.Intersect(enums))
                                                  .Concat(types.Intersect(enums)).Distinct(StringComparer.Ordinal))
            {
                _diagnostics.Add($"bundle: entry id '{duplicate}' appears in more than one of components, dataTypes, enums.");
            }

            _references = new HashSet<string>(_components, StringComparer.Ordinal);
            _references.UnionWith(types);
            _references.UnionWith(enums);
            _references.UnionWith(Ids(bundle.ExternalTypes.Select(t => t.Id), "externalTypes"));
            foreach (var c in bundle.Components)
            {
                AddMemberIds(c.Properties.Select(p => p.Id), $"{c.Id}.properties");
                AddMemberIds(c.Events.Select(e => e.Id), $"{c.Id}.events");
                AddMemberIds(c.Methods.Select(m => m.Id), $"{c.Id}.methods");
            }

            var tokenSets = bundle.Components.Select(c => c.ControlTokens).OfType<ControlTokensKnowledge>()
                .Concat(bundle.StandaloneControlTokens);
            _references.UnionWith(Ids(tokenSets.Select(t => t.Id), "control token sets"));
            _references.UnionWith(Ids(bundle.ExternalTokenValues.Select(t => t.TokenSet), "external token sets"));

            foreach (var d in bundle.DataTypes)
            {
                AddMemberIds(d.Properties.Select(p => p.Id), $"{d.Id}.properties");
            }

            foreach (var e in bundle.Enums)
            {
                AddMemberIds(e.Members.Select(m => m.Id), $"{e.Id}.members");
            }
        }

        public IReadOnlyList<string> Run()
        {
            if (!string.Equals(_bundle.Provenance.Product, _bundle.Product.Id, StringComparison.Ordinal))
            {
                _diagnostics.Add($"bundle: provenance product '{_bundle.Provenance.Product}' does not match product id '{_bundle.Product.Id}'.");
            }

            foreach (var assembly in _bundle.Assemblies)
            {
                if (assembly.Version is { } version && !string.Equals(version, _bundle.Provenance.Version, StringComparison.Ordinal))
                {
                    _diagnostics.Add($"bundle: assembly '{assembly.Name}' version '{version}' does not match provenance version '{_bundle.Provenance.Version}'.");
                }
            }

            ValidateText(_bundle.Product.Description, "product.description");
            Ids(_bundle.Product.Groups.Select(group => group.Id), "product.groups");
            foreach (var group in _bundle.Product.Groups)
            {
                ValidateText(group.Titles, $"{group.Id}.titles");
            }

            foreach (var component in _bundle.Components)
            {
                ValidateComponent(component);
            }

            foreach (var dataType in _bundle.DataTypes)
            {
                Reference(dataType.Id, "assembly", dataType.Assembly, _assemblies);
                ValidateMemberText(dataType.LocalizedSummary, $"{dataType.Id}.summary", dataType.Summary);
                ValidateProperties(dataType.Properties);
            }

            foreach (var entry in _bundle.Enums)
            {
                Reference(entry.Id, "assembly", entry.Assembly, _assemblies);
                ValidateMemberText(entry.LocalizedSummary, $"{entry.Id}.summary", entry.Summary);
                foreach (var member in entry.Members)
                {
                    ValidateMemberText(member.LocalizedSummary, $"{member.Id}.summary", member.Summary);
                }
            }

            Ids(_bundle.GlobalTokens.Select(t => t.Name), "globalTokens");
            foreach (var token in _bundle.GlobalTokens)
            {
                Reference(token.Name, "assembly", token.Assembly, _assemblies);
                ValidateMemberText(token.LocalizedSummary, $"{token.Name}.summary", token.Summary);
                ValidateValues(token.Name, token.Values);
            }

            foreach (var tokenSet in _bundle.StandaloneControlTokens)
            {
                Reference(tokenSet.Id, "assembly", tokenSet.Assembly ?? "", _assemblies);
                if (tokenSet.Identity is not null)
                {
                    _diagnostics.Add($"bundle: standalone token set '{tokenSet.Id}' cannot have a control identity.");
                }
                ValidateTokenSet(tokenSet);
            }

            foreach (var tokenSet in _bundle.ExternalTokenValues)
            {
                Ids(tokenSet.Values.Select(t => t.Token), $"{tokenSet.TokenSet}.values");
                foreach (var token in tokenSet.Values)
                {
                    ValidateValues($"{tokenSet.TokenSet}/{token.Token}", token.Values);
                }
            }

            Ids(_bundle.Guides.Select(g => g.Id), "guides");
            foreach (var guide in _bundle.Guides)
            {
                ValidateText(guide.Content, $"{guide.Id}.content");
                References(guide.Id, "references", guide.References, _references);
                References(guide.Id, "examples", guide.Examples, _examples);
            }

            foreach (var rule in _bundle.Rules)
            {
                ValidateText(rule.Statement, $"{rule.Id}.statement");
                References(rule.Id, "references", rule.References, _references);
            }

            foreach (var example in _bundle.Examples)
            {
                ValidateText(example.Titles, $"{example.Id}.titles");
            }

            Ids(_bundle.ExtensionDescriptors.Select(d => d.Namespace), "extensionDescriptors");
            foreach (var descriptor in _bundle.ExtensionDescriptors)
            {
                RequireLanguages(descriptor.Titles, $"{descriptor.Namespace}.titles");
                ValidateText(descriptor.Titles, $"{descriptor.Namespace}.titles");
                Ids(descriptor.Fields.Select(f => f.Name), $"{descriptor.Namespace}.fields");
                foreach (var field in descriptor.Fields)
                {
                    var fieldPath = $"{descriptor.Namespace}.{field.Name}";
                    RequireLanguages(field.Titles, $"{fieldPath}.titles");
                    ValidateText(field.Titles, $"{fieldPath}.titles");
                    if (field.Type is not ("string" or "number" or "boolean" or "id" or "string[]" or "number[]" or "id[]"))
                    {
                        _diagnostics.Add($"bundle: invalid extension type '{field.Type}' in '{fieldPath}'.");
                    }
                }
            }

            ValidateExtensions(_bundle.Extensions, "document", _bundle.Product.Id);
            foreach (var component in _bundle.Components)
            {
                ValidateExtensions(component.Extensions, "component", component.Id);
            }

            return _diagnostics;
        }

        private void ValidateExtensions(List<ExtensionEntryKnowledge> extensions, string scope, string source)
        {
            Ids(extensions.Select(e => e.Namespace), $"{source}.extensions");
            foreach (var extension in extensions)
            {
                var descriptor = _bundle.ExtensionDescriptors.FirstOrDefault(d => d.Namespace == extension.Namespace && d.Scope == scope);
                if (descriptor is null)
                {
                    _diagnostics.Add($"bundle: '{source}' extension '{extension.Namespace}' has no '{scope}' descriptor.");
                    continue;
                }

                Ids(extension.Fields.Select(f => f.Name), $"{source}.{extension.Namespace}");
                foreach (var field in extension.Fields)
                {
                    var name = $"{extension.Namespace}.{field.Name}";
                    if (!descriptor.Fields.Any(f => f.Name == field.Name && f.Type == field.Type))
                    {
                        _diagnostics.Add($"bundle: field '{name}' on '{source}' does not match its descriptor.");
                    }
                    if (field.Type is "id" or "id[]")
                    {
                        References(source, name, field.Values, _references);
                    }
                }
            }
        }

        private void RequireLanguages(LocalizedText text, string path)
        {
            foreach (var language in _languages.OrderBy(l => l, StringComparer.Ordinal))
            {
                if (!text.TryGet(language, out var value) || string.IsNullOrWhiteSpace(value))
                {
                    _diagnostics.Add($"bundle: '{path}' is missing language '{language}'.");
                }
            }
        }

        private void ValidateComponent(ComponentKnowledge component)
        {
            Reference(component.Id, "assembly", component.Assembly, _assemblies);
            if (_bundle.Provenance.ConformanceLevel == "L1" || component.LocalizedSummary is not { Count: > 0 })
            {
                ValidateMemberText(component.LocalizedSummary, $"{component.Id}.summary", component.Summary);
            }
            else
            {
                ValidateText(component.LocalizedSummary, $"{component.Id}.summary");
            }

            ValidateProperties(component.Properties);
            foreach (var member in component.Events)
            {
                ValidateMemberText(member.LocalizedSummary, $"{member.Id}.summary", member.Summary);
            }

            foreach (var member in component.Methods)
            {
                ValidateMemberText(member.LocalizedSummary, $"{member.Id}.summary", member.Summary);
            }

            foreach (var pseudo in component.PseudoClasses)
            {
                ValidateMemberText(pseudo.LocalizedSummary, $"{component.Id}/{pseudo.Name}.summary", pseudo.Summary);
            }

            foreach (var part in component.SemanticParts)
            {
                ValidateMemberText(part.LocalizedSummary, $"{component.Id}/{part.Name}.summary", english: null);
            }

            if (component.ControlTokens is { } tokenSet)
            {
                ValidateTokenSet(tokenSet);
            }

            if (component.NarrativeOf is { } owner)
            {
                Reference(component.Id, "narrativeOf", owner, _components);
            }
            else if (component.Narrative is { } n)
            {
                ValidateText(n.Usage, $"{component.Id}.narrative.usage");
                ValidateText(n.NotUsage, $"{component.Id}.narrative.notUsage");
                ValidateText(n.Composition, $"{component.Id}.narrative.composition");
                ValidateText(n.Pitfalls, $"{component.Id}.narrative.pitfalls");
                foreach (var alternative in n.Alternatives)
                {
                    Reference(component.Id, "alternatives[].component", alternative.Component, _components);
                    ValidateText(alternative.When, $"{component.Id}.narrative.alternatives.when");
                }

                References(component.Id, "references", n.References, _references);
                References(component.Id, "rules", n.Rules, _rules);
                References(component.Id, "examples", n.Examples, _examples);
            }
        }

        private void ValidateTokenSet(ControlTokensKnowledge tokenSet)
        {
            Ids(tokenSet.Tokens.Select(t => t.Name), $"{tokenSet.Id}.tokens");
            foreach (var token in tokenSet.Tokens)
            {
                var id = $"{tokenSet.Id}/{token.Name}";
                ValidateMemberText(token.LocalizedSummary, $"{id}.summary", token.Summary);
                ValidateValues(id, token.Values);
            }
        }

        private void ValidateProperties(List<PropertyKnowledge> properties)
        {
            foreach (var property in properties)
            {
                ValidateMemberText(property.LocalizedSummary, $"{property.Id}.summary", property.Summary);
            }
        }

        private void AddMemberIds(IEnumerable<string> values, string array) => _references.UnionWith(Ids(values, array));

        private HashSet<string> Ids(IEnumerable<string> values, string array)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in values)
            {
                if (!ids.Add(id))
                {
                    _diagnostics.Add($"bundle: duplicate id '{id}' in {array}.");
                }
            }

            return ids;
        }

        private void References(string owner, string field, IEnumerable<string> references, HashSet<string> targets)
        {
            foreach (var reference in references)
            {
                Reference(owner, field, reference, targets);
            }
        }

        private void Reference(string owner, string field, string? reference, HashSet<string> targets)
        {
            if (reference is null || !targets.Contains(reference))
            {
                _diagnostics.Add($"bundle: '{field}' of '{owner}' references missing '{reference}'.");
            }
        }

        private void ValidateValues(string token, List<TokenVariantValueKnowledge> values)
        {
            Ids(values.Select(v => v.Variant), $"{token}.values");
            foreach (var value in values)
            {
                if (!_variants.Contains(value.Variant))
                {
                    _diagnostics.Add($"bundle: values of '{token}' reference undeclared variant '{value.Variant}'.");
                }
            }
        }

        private void ValidateMemberText(LocalizedText? text, string location, string? english)
        {
            ValidateText(text, location, allowEnglish: true);
            if (text is { Count: > 0 } && english is null && !text.TryGet("en", out _))
            {
                _diagnostics.Add($"bundle: member summary in {location} is missing its English source.");
            }
        }

        private void ValidateText(LocalizedText? text, string location, bool allowEnglish = false)
        {
            if (text is null)
            {
                return;
            }

            foreach (var entry in text)
            {
                if (!_languages.Contains(entry.Key) && !(allowEnglish && entry.Key == "en"))
                {
                    _diagnostics.Add($"bundle: language '{entry.Key}' in {location} is not declared by the product.");
                }
            }
        }
    }
}
