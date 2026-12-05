using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.Extraction.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Contributors;

/// <summary>
/// Property knowledge (K15, K16 register/override, K19, K26 obsolete) and <c>contentProperty</c> for every component
/// emitted by <see cref="ComponentContributor"/>. Walks the component and its base chain (Avalonia assemblies included):
/// Avalonia property fields of every type, plain CLR properties of source types only. Members are ordered by declaring
/// type (component first, then bases nearest to farthest), then by name (ID as tie-break); a name already seen nearer is
/// skipped (<see cref="NearestWins"/>). Members whose logical name (<see cref="ExportMemberNames"/>) the component's
/// <c>LLMsExclude</c> declarations name are not emitted and claim that name.
/// </summary>
internal sealed class PropertyContributor : IKnowledgeContributor
{
    private const string TemplateSuffix = "Template";

    public string Id => "builtin.properties";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var run = new Run(context, new WellKnownTypes(context.Compilation));
        foreach (var component in knowledge.Document.Components)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (run.FindSourceType(component.Id) is { } type)
            {
                run.Describe(type, component);
            }
        }
    }

    /// <summary>
    /// A plain CLR property as knowledge (<c>kind=clr</c>); <c>null</c> for non-public, static, indexer, unresolved or ID-less
    /// properties. Exclusions are applied by the caller. Shared with <see cref="DataTypeContributor"/>.
    /// </summary>
    internal static PropertyKnowledge? DescribeClr(IPropertySymbol clr, string declaredBy, KnowledgeContext context, WellKnownTypes types)
    {
        if (!IsPublicInstance(clr)
            || TypeNames.ContainsError(clr.Type)
            || !SymbolIds.TryDocId(clr, out var id))
        {
            return null;
        }

        return new PropertyKnowledge
        {
            Id = id,
            Name = clr.Name,
            Kind = "clr",
            Type = TypeNames.Display(clr.Type),
            DeclaredBy = declaredBy,
            Access = ClrAccess(clr),
            DependsOn = DependsOn(clr, types),
            Summary = DocComments.Summary(clr, context.ReferenceDocs),
            Obsolete = ObsoleteParser.Read(clr),
        };
    }

    private sealed class Run
    {
        private readonly KnowledgeContext _context;
        private readonly Compilation _compilation;
        private readonly WellKnownTypes _types;
        private readonly Dictionary<INamedTypeSymbol, List<PropertyOverride>> _overrides =
            new Dictionary<INamedTypeSymbol, List<PropertyOverride>>(SymbolEqualityComparer.Default);

        public Run(KnowledgeContext context, WellKnownTypes types)
        {
            _context = context;
            _compilation = context.Compilation;
            _types = types;
        }

        public INamedTypeSymbol? FindSourceType(string id)
            => TypeChain.FindSourceType(id, _compilation);

        public void Describe(INamedTypeSymbol component, ComponentKnowledge knowledge)
        {
            var chain = TypeChain.Of(component);
            var distances = new Dictionary<INamedTypeSymbol, int>(SymbolEqualityComparer.Default);
            for (var i = 0; i < chain.Count; i++)
            {
                distances[chain[i].OriginalDefinition] = i;
            }

            var overrides = chain.Where(IsSource).SelectMany(OverridesOf).ToList();
            var excluded = _context.Exports.ExcludedMemberNames(component);
            var names = new NearestWins();
            var valueTypes = new List<(PropertyKnowledge Property, ITypeSymbol Type)>();
            foreach (var type in chain)
            {
                if (!SymbolIds.TryOf(type, _compilation, out var declaredBy))
                {
                    break;
                }

                var ignored = new HashSet<string>(StringComparer.Ordinal);
                var declared = DeclaredProperties(type, declaredBy, distances, overrides, excluded, ignored);
                declared.Sort((x, y) =>
                {
                    var byName = string.CompareOrdinal(x.Property.Name, y.Property.Name);
                    return byName != 0 ? byName : string.CompareOrdinal(x.Property.Id, y.Property.Id);
                });
                valueTypes.AddRange(names.Admit(declared, entry => entry.Property.Name, ignored));
            }

            foreach (var (property, type) in valueTypes)
            {
                property.TemplateOf = TemplateOf(property, type, valueTypes);
            }

            knowledge.Properties.AddRange(valueTypes.Select(entry => entry.Property));
            knowledge.ContentProperty = ContentProperty(chain);
        }

        private List<(PropertyKnowledge Property, ITypeSymbol Type)> DeclaredProperties(
            INamedTypeSymbol type,
            string declaredBy,
            Dictionary<INamedTypeSymbol, int> distances,
            List<PropertyOverride> overrides,
            ISet<string> excluded,
            HashSet<string> ignored)
        {
            var result = new List<(PropertyKnowledge, ITypeSymbol)>();
            // Names backed by an Avalonia property field (ignored or not): their CLR wrappers are never plain CLR properties.
            var avaloniaNames = new HashSet<string>(StringComparer.Ordinal);
            var fields = type.GetMembers()
                             .OfType<IFieldSymbol>()
                             .Where(f => f.IsStatic && f.IsReadOnly && f.DeclaredAccessibility == Accessibility.Public)
                             .OrderBy(f => f.Name, StringComparer.Ordinal);
            foreach (var field in fields)
            {
                var resolved = AvaloniaPropertyResolver.Resolve(field, _compilation, _types);
                if (resolved is null)
                {
                    continue;
                }

                avaloniaNames.Add(resolved.Name);
                // A non-public wrapper (e.g. Visual.VisualParent) only tells that the property is not settable from outside.
                var anyWrapper = FindWrapper(type, resolved.Name);
                var wrapper = anyWrapper is not null && anyWrapper.DeclaredAccessibility == Accessibility.Public ? anyWrapper : null;
                // The field name, its stem and the property name (that of the public wrapper, if any) all match an exclusion.
                if (excluded.Contains(resolved.Name) || ExportMemberNames.Of(field, _types).Any(excluded.Contains))
                {
                    ignored.Add(resolved.Name);
                    continue;
                }

                if (TypeNames.ContainsError(resolved.ValueType)
                    || !SymbolIds.TryDocId((ISymbol?)wrapper ?? field, out var id))
                {
                    continue;
                }

                var property = new PropertyKnowledge
                {
                    Id = id,
                    Name = resolved.Name,
                    Kind = resolved.Kind,
                    Type = TypeNames.Display(resolved.ValueType),
                    AttachedTargetType = resolved.AttachedTargetType is { } host && !TypeNames.ContainsError(host)
                        ? TypeNames.Display(host) : null,
                    DeclaredBy = declaredBy,
                    Access = Access(resolved, anyWrapper),
                    BindingMode = resolved.BindingMode,
                    Inherits = resolved.Inherits,
                    Defaults = Defaults(resolved, distances, overrides),
                    DependsOn = wrapper is null ? new List<string>() : DependsOn(wrapper, _types),
                    Summary = (wrapper is null ? null : DocComments.Summary(wrapper, _context.ReferenceDocs))
                              ?? DocComments.Summary(field, _context.ReferenceDocs),
                    Obsolete = (wrapper is null ? null : ObsoleteParser.Read(wrapper)) ?? ObsoleteParser.Read(field),
                };
                result.Add((property, resolved.ValueType));
            }

            if (!IsSource(type))
            {
                return result;
            }

            foreach (var clr in type.GetMembers().OfType<IPropertySymbol>())
            {
                if (avaloniaNames.Contains(clr.Name))
                {
                    continue;
                }

                if (IsPublicInstance(clr) && excluded.Contains(clr.Name))
                {
                    ignored.Add(clr.Name);
                    continue;
                }

                if (DescribeClr(clr, declaredBy, _context, _types) is { } property)
                {
                    result.Add((property, clr.Type));
                }
            }

            return result;
        }

        /// <summary>
        /// <c>read-only</c> for a direct property without a setter, or whose wrapper has no public setter. Non-public members of
        /// referenced assemblies are not imported, so a metadata direct property without a visible public wrapper is read-only too.
        /// </summary>
        private static string Access(ResolvedProperty resolved, IPropertySymbol? wrapper)
        {
            if (resolved.ReadOnly)
            {
                return "read-only";
            }

            if (wrapper is not null)
            {
                return ClrAccess(wrapper);
            }

            return resolved.Kind == "direct" && !resolved.HasRegistration ? "read-only" : "read-write";
        }

        /// <summary><c>register</c> first, then <c>override</c>s whose owner is in the chain, farthest owner first.</summary>
        private static List<DefaultValueKnowledge> Defaults(
            ResolvedProperty resolved,
            Dictionary<INamedTypeSymbol, int> distances,
            List<PropertyOverride> overrides)
        {
            var defaults = new List<DefaultValueKnowledge>();
            if (resolved.DefaultExpression is not null)
            {
                defaults.Add(new DefaultValueKnowledge { Source = "register", Value = resolved.DefaultExpression });
            }

            // AddOwner metadata is applied when the field initializes, before any static constructor body runs.
            var applicable = resolved.OwnerDefaults
                                     .Concat(overrides.Where(o => SymbolEqualityComparer.Default.Equals(o.SourceField, resolved.SourceField)))
                                     .Select(o => (Override: o, Distance: distances.TryGetValue(o.Owner.OriginalDefinition, out var d) ? d : -1))
                                     .Where(o => o.Distance >= 0)
                                     .OrderByDescending(o => o.Distance);
            foreach (var (item, _) in applicable)
            {
                defaults.Add(new DefaultValueKnowledge { Source = "override", Value = item.Expression });
            }

            return defaults;
        }

        private List<PropertyOverride> OverridesOf(INamedTypeSymbol type)
        {
            var definition = type.OriginalDefinition;
            if (!_overrides.TryGetValue(definition, out var found))
            {
                found = AvaloniaPropertyResolver.FindOverrides(definition, _compilation, _types);
                _overrides.Add(definition, found);
            }

            return found;
        }

        private string? TemplateOf(PropertyKnowledge property, ITypeSymbol type, List<(PropertyKnowledge Property, ITypeSymbol Type)> all)
        {
            var name = property.Name;
            if (name.Length <= TemplateSuffix.Length
                || !name.EndsWith(TemplateSuffix, StringComparison.Ordinal)
                || !IsDataTemplate(type))
            {
                return null;
            }

            var target = name.Substring(0, name.Length - TemplateSuffix.Length);
            foreach (var (candidate, _) in all)
            {
                if (string.Equals(candidate.Name, target, StringComparison.Ordinal))
                {
                    return candidate.Id;
                }
            }

            return null;
        }

        private bool IsDataTemplate(ITypeSymbol type)
        {
            var template = _types.DataTemplate;
            return template is not null
                   && (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, template)
                       || type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, template)));
        }

        /// <summary>The nearest public instance property carrying <c>[Content]</c>.</summary>
        private string? ContentProperty(List<INamedTypeSymbol> chain)
        {
            if (_types.ContentAttribute is null)
            {
                return null;
            }

            foreach (var type in chain)
            {
                var content = type.GetMembers()
                                  .OfType<IPropertySymbol>()
                                  .Where(p => IsPublicInstance(p) && WellKnownTypes.Has(p, _types.ContentAttribute))
                                  .OrderBy(p => p.Name, StringComparer.Ordinal)
                                  .FirstOrDefault();
                if (content is not null && SymbolIds.TryDocId(content, out var id))
                {
                    return id;
                }
            }

            return null;
        }

        private bool IsSource(INamedTypeSymbol type) => TypeChain.IsSource(type, _compilation);
    }

    /// <summary>The CLR wrapper of an Avalonia property: the same-named instance property of the declaring type, of any accessibility.</summary>
    internal static IPropertySymbol? FindWrapper(INamedTypeSymbol type, string name)
        => type.GetMembers(name)
               .OfType<IPropertySymbol>()
               .Where(p => !p.IsStatic && !p.IsIndexer && p.ExplicitInterfaceImplementations.IsEmpty)
               .OrderByDescending(p => p.DeclaredAccessibility == Accessibility.Public)
               .FirstOrDefault();

    internal static bool IsPublicInstance(IPropertySymbol property)
        => !property.IsStatic && !property.IsIndexer && property.DeclaredAccessibility == Accessibility.Public;

    /// <summary><c>read-only</c> without a public setter (or for a non-public property), <c>init-only</c> for a public <c>init</c> accessor.</summary>
    private static string ClrAccess(IPropertySymbol property)
    {
        var setter = property.SetMethod;
        if (property.DeclaredAccessibility != Accessibility.Public || setter is null || setter.DeclaredAccessibility != Accessibility.Public)
        {
            return "read-only";
        }

        return setter.IsInitOnly ? "init-only" : "read-write";
    }

    private static List<string> DependsOn(IPropertySymbol property, WellKnownTypes types)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var attribute in property.GetAttributes())
        {
            if (WellKnownTypes.Is(attribute, types.DependsOnAttribute)
                && attribute.ConstructorArguments.Length > 0
                && attribute.ConstructorArguments[0].Value is string { Length: > 0 } name)
            {
                names.Add(name);
            }
        }

        return names.ToList();
    }
}
