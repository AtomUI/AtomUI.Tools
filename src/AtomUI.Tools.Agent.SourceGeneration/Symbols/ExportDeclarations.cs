using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.SourceGeneration.Contributors;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>
/// The assembly-level LLMs export declarations of one compilation (<c>LLMsExport</c>, <c>LLMsExportDataTypes</c>,
/// <c>LLMsExclude</c>, normally in <c>Properties/LLMsExports.cs</c>), validated and resolved once. The extractors read the
/// exported surface from here; the analyzer reports <see cref="Problems"/> (<c>ATOMUIAGENT004</c>, <c>009</c>–<c>012</c>).
/// Every collection is independent of declaration order. The member existence check of <c>LLMsExclude</c> (<c>012</c>) binds
/// the base chain's registrations, so it runs only when <see cref="Problems"/> is first read; the extractors never pay for it.
/// </summary>
internal sealed class ExportDeclarations
{
    public const string GroupRule = "ATOMUIAGENT004";
    public const string FileRule = "ATOMUIAGENT009";
    public const string TargetRule = "ATOMUIAGENT010";
    public const string DuplicateRule = "ATOMUIAGENT011";
    public const string MemberRule = "ATOMUIAGENT012";

    private const string DeclarationFileSuffix = "Properties/LLMsExports.cs";
    private const string DefaultItemsProperty = "ItemsSource";
    private const string PropertyFieldSuffix = "Property";

    /// <summary>Output IDs of <c>LLMsCategory</c>, indexed by enum value (contract order).</summary>
    private static readonly string[] CategoryIds =
    {
        "general", "layout", "navigation", "data-entry", "data-display", "feedback", "window", "visualization", "code", "ai", "other",
    };

    /// <summary>Output names of <c>LLMsExportKind</c>, indexed by enum value.</summary>
    private static readonly string[] KindNames = { "control", "item", "service", "helper" };

    private static readonly Regex KebabCase = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant);

    private readonly Dictionary<INamedTypeSymbol, ComponentExport> _components;
    private readonly HashSet<INamedTypeSymbol> _dataTypes;
    private readonly HashSet<INamedTypeSymbol> _excludedTypes;
    private readonly Dictionary<INamedTypeSymbol, HashSet<string>> _excludedMembers;
    private readonly Lazy<IReadOnlyList<DeclarationProblem>> _problems;

    private ExportDeclarations(
        Dictionary<INamedTypeSymbol, ComponentExport> components,
        HashSet<INamedTypeSymbol> dataTypes,
        HashSet<INamedTypeSymbol> excludedTypes,
        Dictionary<INamedTypeSymbol, HashSet<string>> excludedMembers,
        Func<IReadOnlyList<DeclarationProblem>> problems)
    {
        _components = components;
        _dataTypes = dataTypes;
        _excludedTypes = excludedTypes;
        _excludedMembers = excludedMembers;
        _problems = new Lazy<IReadOnlyList<DeclarationProblem>>(problems);
        Components = components.Values.OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        DataTypes = dataTypes.Select(t => (Type: t, Id: DocId(t))).OrderBy(t => t.Id, StringComparer.Ordinal).Select(t => t.Type).ToList();
    }

    /// <summary>Exported components, one per type, ordered by type documentation comment ID.</summary>
    public IReadOnlyList<ComponentExport> Components { get; }

    /// <summary>Exported data types (declared and automatic, minus whole-type exclusions), ordered by documentation comment ID.</summary>
    public IReadOnlyList<INamedTypeSymbol> DataTypes { get; }

    /// <summary>
    /// Declaration problems for the analyzer, ordered by source position, one per (ID, location, argument). Computed on first
    /// read, including the <c>LLMsExclude</c> member existence check (<c>012</c>).
    /// </summary>
    public IReadOnlyList<DeclarationProblem> Problems => _problems.Value;

    /// <summary><c>true</c> once <see cref="Problems"/> (and with it the member existence check) has been computed.</summary>
    public bool ProblemsComputed => _problems.IsValueCreated;

    public static ExportDeclarations Read(Compilation compilation, WellKnownTypes types, CancellationToken token)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }

        if (types is null)
        {
            throw new ArgumentNullException(nameof(types));
        }

        return new Reader(compilation, types, token).Read();
    }

    /// <summary>The export of <paramref name="type"/>'s definition; <c>null</c> when it is not exported.</summary>
    public ComponentExport? FindComponent(INamedTypeSymbol type)
        => type is not null && _components.TryGetValue(type.OriginalDefinition, out var export) ? export : null;

    public bool IsDataType(INamedTypeSymbol type) => type is not null && _dataTypes.Contains(type.OriginalDefinition);

    /// <summary><c>true</c> when the type is excluded as a whole by <c>LLMsExclude(typeof(T))</c>.</summary>
    public bool IsTypeExcluded(INamedTypeSymbol type) => type is not null && _excludedTypes.Contains(type.OriginalDefinition);

    /// <summary>
    /// The member names excluded for <paramref name="type"/>: the union of <c>LLMsExclude(typeof(T), member)</c> over the
    /// type and its base chain (only types of this assembly carry declarations). Matched against <see cref="ExportMemberNames"/>.
    /// </summary>
    public ISet<string> ExcludedMemberNames(INamedTypeSymbol type)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (type is null)
        {
            return names;
        }

        foreach (var chainType in TypeChain.Of(type))
        {
            if (_excludedMembers.TryGetValue(chainType.OriginalDefinition, out var excluded))
            {
                names.UnionWith(excluded);
            }
        }

        return names;
    }

    /// <summary>
    /// Infrastructure by convention: the namespace ends with <c>.Primitives</c> or <c>.Internal</c>, or contains
    /// <c>.Primitives.</c> or <c>.Internal.</c> (ordinal). Only relaxes <c>ATOMUIAGENT008</c>.
    /// </summary>
    public static bool IsConventionExcluded(INamedTypeSymbol type)
    {
        if (type?.ContainingNamespace is not { IsGlobalNamespace: false } ns)
        {
            return false;
        }

        var name = ns.ToDisplayString();
        return name.EndsWith(".Primitives", StringComparison.Ordinal)
               || name.EndsWith(".Internal", StringComparison.Ordinal)
               || name.IndexOf(".Primitives.", StringComparison.Ordinal) >= 0
               || name.IndexOf(".Internal.", StringComparison.Ordinal) >= 0;
    }

    /// <summary>
    /// <c>true</c> when the tree's path, with <c>\</c> normalized to <c>/</c>, is <c>Properties/LLMsExports.cs</c> or ends with
    /// <c>/Properties/LLMsExports.cs</c>, ignoring case. A tree without a path never is.
    /// </summary>
    public static bool IsDeclarationFile(SyntaxTree? tree)
    {
        if (tree is null || string.IsNullOrEmpty(tree.FilePath))
        {
            return false;
        }

        var path = tree.FilePath.Replace('\\', '/');
        return string.Equals(path, DeclarationFileSuffix, StringComparison.OrdinalIgnoreCase)
               || path.EndsWith("/" + DeclarationFileSuffix, StringComparison.OrdinalIgnoreCase);
    }

    private static string DocId(ISymbol symbol) => SymbolIds.TryDocId(symbol, out var id) ? id : symbol.ToDisplayString();

    private static string Display(ITypeSymbol type) => type.OriginalDefinition.ToDisplayString();

    /// <summary>One pass over <c>compilation.Assembly.GetAttributes()</c>.</summary>
    private sealed class Reader
    {
        private readonly Compilation _compilation;
        private readonly WellKnownTypes _types;
        private readonly CancellationToken _token;
        private readonly List<DeclarationProblem> _problems = new List<DeclarationProblem>();
        private readonly List<Candidate> _exports = new List<Candidate>();
        private readonly List<Candidate> _selected = new List<Candidate>();
        private readonly HashSet<INamedTypeSymbol> _explicitDataTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        private readonly Dictionary<INamedTypeSymbol, Location> _excludedTypes = new Dictionary<INamedTypeSymbol, Location>(SymbolEqualityComparer.Default);
        private readonly Dictionary<INamedTypeSymbol, HashSet<string>> _excludedMembers = new Dictionary<INamedTypeSymbol, HashSet<string>>(SymbolEqualityComparer.Default);
        private readonly List<MemberCheck> _memberChecks = new List<MemberCheck>();

        public Reader(Compilation compilation, WellKnownTypes types, CancellationToken token)
        {
            _compilation = compilation;
            _types = types;
            _token = token;
        }

        public ExportDeclarations Read()
        {
            var attributes = _compilation.Assembly.GetAttributes()
                                         .Where(a => WellKnownTypes.Is(a, _types.LLMsExportAttribute)
                                                     || WellKnownTypes.Is(a, _types.LLMsExportDataTypesAttribute)
                                                     || WellKnownTypes.Is(a, _types.LLMsExcludeAttribute))
                                         .Select(a => (Attribute: a, Location: LocationOf(a)))
                                         .OrderBy(a => a.Location, LocationComparer.Instance)
                                         .ToList();
            foreach (var (attribute, location) in attributes)
            {
                _token.ThrowIfCancellationRequested();
                if (location.IsInSource && !IsDeclarationFile(location.SourceTree))
                {
                    Report(FileRule, location, ShortName(attribute));
                }

                if (WellKnownTypes.Is(attribute, _types.LLMsExportAttribute))
                {
                    ReadExport(attribute, location);
                }
                else if (WellKnownTypes.Is(attribute, _types.LLMsExportDataTypesAttribute))
                {
                    ReadDataTypes(attribute, location);
                }
                else
                {
                    ReadExclude(attribute, location);
                }
            }

            var components = SelectComponents();
            CheckGroups();
            CheckItemsProperties();
            var dataTypes = CollectDataTypes(components.Values);
            var excluded = new HashSet<INamedTypeSymbol>(_excludedTypes.Keys, SymbolEqualityComparer.Default);
            return new ExportDeclarations(components, dataTypes, excluded, _excludedMembers, Problems);
        }

        /// <summary>
        /// The recorded problems plus the deferred member existence checks (012), without duplicates, ordered by location, then
        /// ID, then argument. Runs at most once, when <see cref="ExportDeclarations.Problems"/> is first read.
        /// </summary>
        private IReadOnlyList<DeclarationProblem> Problems()
        {
            var chainNames = new Dictionary<INamedTypeSymbol, HashSet<string>>(SymbolEqualityComparer.Default);
            foreach (var check in _memberChecks)
            {
                if (!chainNames.TryGetValue(check.Type, out var known))
                {
                    known = ExportMemberNames.OfChain(check.Type, _types, _compilation);
                    chainNames.Add(check.Type, known);
                }

                if (!known.Contains(check.Member))
                {
                    Report(MemberRule, check.Location, Display(check.Type) + "." + check.Member);
                }
            }

            // A group can be both non-kebab and spread over categories: one problem per ID, location and argument.
            var seen = new HashSet<(string, Location, string)>();
            var problems = _problems.Where(p => seen.Add((p.DiagnosticId, p.Location, p.MessageArgument))).ToList();
            problems.Sort((x, y) =>
            {
                var byLocation = LocationComparer.Instance.Compare(x.Location, y.Location);
                if (byLocation != 0)
                {
                    return byLocation;
                }

                var byId = string.CompareOrdinal(x.DiagnosticId, y.DiagnosticId);
                return byId != 0 ? byId : string.CompareOrdinal(x.MessageArgument, y.MessageArgument);
            });
            return problems;
        }

        private void ReadExport(AttributeData attribute, Location location)
        {
            if (attribute.ConstructorArguments.Length != 2
                || Target(attribute.ConstructorArguments[0], location) is not { } type)
            {
                return;
            }

            var categoryOrder = EnumValue(attribute.ConstructorArguments[1]);
            if (categoryOrder < 0 || categoryOrder >= CategoryIds.Length)
            {
                categoryOrder = CategoryIds.Length - 1;
            }

            string? group = null;
            var kindOrder = 0;
            var itemData = new List<ITypeSymbol>();
            string? itemsProperty = null;
            foreach (var argument in attribute.NamedArguments)
            {
                switch (argument.Key)
                {
                    case "Group":
                        group = argument.Value.Value as string;
                        break;
                    case "Kind":
                        var value = EnumValue(argument.Value);
                        kindOrder = value >= 0 && value < KindNames.Length ? value : 0;
                        break;
                    case "ItemData" when argument.Value.Kind == TypedConstantKind.Array && !argument.Value.IsNull && !argument.Value.Values.IsDefault:
                        foreach (var item in argument.Value.Values)
                        {
                            if (item.Value is ITypeSymbol itemType && itemType.TypeKind != TypeKind.Error)
                            {
                                itemData.Add(itemType is INamedTypeSymbol named ? named.OriginalDefinition : itemType);
                            }
                        }

                        break;
                    case "ItemsProperty":
                        itemsProperty = argument.Value.Value as string;
                        break;
                }
            }

            var groupLocation = NamedArgumentLocation(attribute, "Group") ?? location;
            if (group is not null && !KebabCase.IsMatch(group))
            {
                Report(GroupRule, groupLocation, group);
            }

            // An empty or blank group is reported above and then treated as not set (no "group" is written).
            if (string.IsNullOrWhiteSpace(group))
            {
                group = null;
            }

            _exports.Add(new Candidate(
                new ComponentExport(type, DocId(type), CategoryIds[categoryOrder], categoryOrder, group, KindNames[kindOrder], itemData,
                                    string.IsNullOrEmpty(itemsProperty) ? DefaultItemsProperty : itemsProperty!, location),
                kindOrder,
                itemsProperty,
                string.Join(";", itemData.Select(DocId)),
                groupLocation,
                itemsProperty is null ? null : NamedArgumentLocation(attribute, "ItemsProperty") ?? location));
        }

        private void ReadDataTypes(AttributeData attribute, Location location)
        {
            if (attribute.ConstructorArguments.Length != 1
                || attribute.ConstructorArguments[0].Kind != TypedConstantKind.Array
                || attribute.ConstructorArguments[0].IsNull
                || attribute.ConstructorArguments[0].Values.IsDefault)
            {
                return;
            }

            var values = attribute.ConstructorArguments[0].Values;
            var positional = PositionalArgumentLocations(attribute);
            for (var i = 0; i < values.Length; i++)
            {
                var argumentLocation = positional.Count == values.Length ? positional[i] : location;
                if (Target(values[i], argumentLocation) is { } type)
                {
                    _explicitDataTypes.Add(type);
                }
            }
        }

        private void ReadExclude(AttributeData attribute, Location location)
        {
            if (attribute.ConstructorArguments.Length is < 1 or > 2
                || Target(attribute.ConstructorArguments[0], location) is not { } type)
            {
                return;
            }

            if (attribute.ConstructorArguments.Length == 1)
            {
                if (!_excludedTypes.ContainsKey(type))
                {
                    _excludedTypes.Add(type, location);
                }

                return;
            }

            if (attribute.ConstructorArguments[1].Value is not string member)
            {
                return;
            }

            if (!_excludedMembers.TryGetValue(type, out var names))
            {
                names = new HashSet<string>(StringComparer.Ordinal);
                _excludedMembers.Add(type, names);
            }

            names.Add(member);
            var positional = PositionalArgumentLocations(attribute);
            _memberChecks.Add(new MemberCheck(type, member, positional.Count == 2 ? positional[1] : location));
        }

        /// <summary>A <c>typeof</c> argument naming a public type of this assembly (as its definition); otherwise 010 and <c>null</c>.</summary>
        private INamedTypeSymbol? Target(TypedConstant argument, Location location)
        {
            if (argument.Value is not ITypeSymbol type || type.TypeKind == TypeKind.Error)
            {
                // A missing or unresolved typeof is already a compiler error.
                return null;
            }

            if (type is INamedTypeSymbol named
                && TypeChain.IsSource(named.OriginalDefinition, _compilation)
                && ComponentContributor.IsPublicApi(named.OriginalDefinition))
            {
                return named.OriginalDefinition;
            }

            Report(TargetRule, location, Display(type));
            return null;
        }

        /// <summary>
        /// One export per type, a total order independent of declaration order: the smallest category, then the ordinally
        /// smallest group (none first), then the smallest kind, then the ordinally smallest items property as declared (unset
        /// first), then the ordinally smallest item data IDs (joined in declaration order), then the first source location;
        /// every other export of the type is 011. A type that is also excluded as a whole is not exported (011).
        /// </summary>
        private Dictionary<INamedTypeSymbol, ComponentExport> SelectComponents()
        {
            var components = new Dictionary<INamedTypeSymbol, ComponentExport>(SymbolEqualityComparer.Default);
            foreach (var byType in _exports.GroupBy(c => c.Export.Type, SymbolEqualityComparer.Default))
            {
                var ordered = byType.OrderBy(c => c.Export.CategoryOrder)
                                    .ThenBy(c => c.Export.Group ?? "", StringComparer.Ordinal)
                                    .ThenBy(c => c.KindOrder)
                                    .ThenBy(c => c.DeclaredItemsProperty, StringComparer.Ordinal)
                                    .ThenBy(c => c.ItemDataKey, StringComparer.Ordinal)
                                    .ThenBy(c => c.Export.Location, LocationComparer.Instance)
                                    .ToList();
                var type = ordered[0].Export.Type;
                foreach (var rejected in ordered.Skip(1))
                {
                    Report(DuplicateRule, rejected.Export.Location ?? Location.None, Display(type));
                }

                if (_excludedTypes.TryGetValue(type, out var exclusion))
                {
                    Report(DuplicateRule, exclusion, Display(type));
                    continue;
                }

                components.Add(type, ordered[0].Export);
                _selected.Add(ordered[0]);
            }

            return components;
        }

        /// <summary>A group ID used in more than one category: 004 on every export outside the group's smallest category.</summary>
        private void CheckGroups()
        {
            foreach (var byGroup in _selected.Where(c => c.Export.Group is not null).GroupBy(c => c.Export.Group!, StringComparer.Ordinal))
            {
                var first = byGroup.Min(c => c.Export.CategoryOrder);
                foreach (var candidate in byGroup.Where(c => c.Export.CategoryOrder != first))
                {
                    Report(GroupRule, candidate.GroupLocation, byGroup.Key);
                }
            }
        }

        /// <summary>
        /// The items property must be a public instance property, or a public static <c>&lt;name&gt;Property</c> field, on the
        /// component's base chain. Checked when it is set explicitly or the component declares item data.
        /// </summary>
        private void CheckItemsProperties()
        {
            foreach (var candidate in _selected)
            {
                var export = candidate.Export;
                if (candidate.ItemsPropertyLocation is null && export.ItemData.Count == 0)
                {
                    continue;
                }

                var found = TypeChain.Of(export.Type).Any(t =>
                    t.GetMembers(export.ItemsProperty).OfType<IPropertySymbol>().Any(p => p.DeclaredAccessibility == Accessibility.Public && !p.IsStatic && !p.IsIndexer)
                    || t.GetMembers(export.ItemsProperty + PropertyFieldSuffix).OfType<IFieldSymbol>().Any(f => f.DeclaredAccessibility == Accessibility.Public && f.IsStatic));
                if (!found)
                {
                    Report(MemberRule, candidate.ItemsPropertyLocation ?? export.Location ?? Location.None, Display(export.Type) + "." + export.ItemsProperty);
                }
            }
        }

        /// <summary>
        /// Declared data types, plus the item data types declared in this assembly, plus the public non-abstract classes and
        /// records of this assembly that are, derive from or implement an item data type; minus whole-type exclusions and minus
        /// exported components (a component is never a data type; no problem is recorded).
        /// </summary>
        private HashSet<INamedTypeSymbol> CollectDataTypes(IEnumerable<ComponentExport> components)
        {
            var result = new HashSet<INamedTypeSymbol>(_explicitDataTypes, SymbolEqualityComparer.Default);
            var itemData = components.SelectMany(c => c.ItemData).OfType<INamedTypeSymbol>()
                                     .Select(t => t.OriginalDefinition)
                                     .Distinct(SymbolEqualityComparer.Default)
                                     .Cast<INamedTypeSymbol>()
                                     .ToList();
            foreach (var type in itemData)
            {
                if (TypeChain.IsSource(type, _compilation) && ComponentContributor.IsPublicApi(type))
                {
                    result.Add(type);
                }
            }

            if (itemData.Count > 0)
            {
                foreach (var type in ComponentContributor.AllTypes(_compilation.Assembly.GlobalNamespace))
                {
                    _token.ThrowIfCancellationRequested();
                    if (IsDataImplementation(type) && itemData.Any(data => IsOrDerives(type, data)))
                    {
                        result.Add(type);
                    }
                }
            }

            result.ExceptWith(_excludedTypes.Keys);
            // A component is never a data type, whether declared explicitly or matched automatically.
            result.ExceptWith(components.Select(c => c.Type));
            return result;
        }

        private static bool IsDataImplementation(INamedTypeSymbol type)
            => !type.IsAbstract
               && !type.IsStatic
               && (type.TypeKind == TypeKind.Class || (type.TypeKind == TypeKind.Struct && type.IsRecord))
               && ComponentContributor.IsPublicApi(type);

        private static bool IsOrDerives(INamedTypeSymbol type, INamedTypeSymbol data)
            => WellKnownTypes.FindBase(type, data) is not null
               || type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, data));

        private void Report(string id, Location location, string argument) => _problems.Add(new DeclarationProblem(id, location, argument));

        /// <summary>The attribute name as written in source: <c>LLMsExport</c>, <c>LLMsExportDataTypes</c> or <c>LLMsExclude</c>.</summary>
        private static string ShortName(AttributeData attribute)
        {
            const string Suffix = "Attribute";
            var name = attribute.AttributeClass!.Name;
            return name.EndsWith(Suffix, StringComparison.Ordinal) ? name.Substring(0, name.Length - Suffix.Length) : name;
        }

        private static int EnumValue(TypedConstant constant)
            => constant.Kind == TypedConstantKind.Enum && constant.Value is { } value ? Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture) : -1;

        private static Location LocationOf(AttributeData attribute)
            => attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? Location.None;

        private static Location? NamedArgumentLocation(AttributeData attribute, string name)
            => (attribute.ApplicationSyntaxReference?.GetSyntax() as AttributeSyntax)?.ArgumentList?.Arguments
                   .FirstOrDefault(a => a.NameEquals is { } equals && string.Equals(equals.Name.Identifier.ValueText, name, StringComparison.Ordinal))
                   ?.GetLocation();

        private static List<Location> PositionalArgumentLocations(AttributeData attribute)
            => (attribute.ApplicationSyntaxReference?.GetSyntax() as AttributeSyntax)?.ArgumentList?.Arguments
                   .Where(a => a.NameEquals is null && a.NameColon is null)
                   .Select(a => a.GetLocation())
                   .ToList()
               ?? new List<Location>();
    }

    private sealed class Candidate
    {
        public Candidate(
            ComponentExport export,
            int kindOrder,
            string? declaredItemsProperty,
            string itemDataKey,
            Location groupLocation,
            Location? itemsPropertyLocation)
        {
            Export = export;
            KindOrder = kindOrder;
            DeclaredItemsProperty = declaredItemsProperty;
            ItemDataKey = itemDataKey;
            GroupLocation = groupLocation;
            ItemsPropertyLocation = itemsPropertyLocation;
        }

        public ComponentExport Export { get; }

        /// <summary>The <c>LLMsExportKind</c> enum value, for ordering.</summary>
        public int KindOrder { get; }

        /// <summary>The <c>ItemsProperty</c> argument as declared; <c>null</c> when not set.</summary>
        public string? DeclaredItemsProperty { get; }

        /// <summary>The item data IDs joined in declaration order, for ordering.</summary>
        public string ItemDataKey { get; }

        public Location GroupLocation { get; }

        /// <summary>The explicit <c>ItemsProperty</c> argument; <c>null</c> when the default applies.</summary>
        public Location? ItemsPropertyLocation { get; }
    }

    /// <summary>An <c>LLMsExclude(typeof(T), member)</c> whose member existence (012) is checked when problems are read.</summary>
    private sealed class MemberCheck
    {
        public MemberCheck(INamedTypeSymbol type, string member, Location location)
        {
            Type = type;
            Member = member;
            Location = location;
        }

        public INamedTypeSymbol Type { get; }

        public string Member { get; }

        public Location Location { get; }
    }

    /// <summary>Orders locations by file path (ordinal), then position; locations outside source last.</summary>
    private sealed class LocationComparer : IComparer<Location?>
    {
        public static readonly LocationComparer Instance = new LocationComparer();

        public int Compare(Location? x, Location? y)
        {
            var xPath = x is { IsInSource: true } ? x.SourceTree!.FilePath : null;
            var yPath = y is { IsInSource: true } ? y.SourceTree!.FilePath : null;
            if (xPath is null || yPath is null)
            {
                return (xPath is null).CompareTo(yPath is null);
            }

            var byPath = string.CompareOrdinal(xPath, yPath);
            return byPath != 0 ? byPath : x!.SourceSpan.Start.CompareTo(y!.SourceSpan.Start);
        }
    }
}

/// <summary>One <c>LLMsExport</c> declaration admitted as a component.</summary>
internal sealed class ComponentExport
{
    public ComponentExport(
        INamedTypeSymbol type,
        string id,
        string category,
        int categoryOrder,
        string? group,
        string kind,
        IReadOnlyList<ITypeSymbol> itemData,
        string itemsProperty,
        Location? location)
    {
        Type = type;
        Id = id;
        Category = category;
        CategoryOrder = categoryOrder;
        Group = group;
        Kind = kind;
        ItemData = itemData;
        ItemsProperty = itemsProperty;
        Location = location;
    }

    /// <summary>The exported type, as its definition (open for generics).</summary>
    public INamedTypeSymbol Type { get; }

    /// <summary>The type's documentation comment ID (the ordering key).</summary>
    public string Id { get; }

    /// <summary>The category output ID: <c>general</c>, <c>layout</c>, …, <c>data-entry</c>, <c>ai</c>, <c>other</c>.</summary>
    public string Category { get; }

    /// <summary>The <c>LLMsCategory</c> enum value, for ordering.</summary>
    public int CategoryOrder { get; }

    /// <summary>The product group as declared (also when it violates 004); <c>null</c> when not set, empty or blank.</summary>
    public string? Group { get; }

    /// <summary><c>control</c>, <c>item</c>, <c>service</c> or <c>helper</c>.</summary>
    public string Kind { get; }

    /// <summary>The item data types in declaration order (definitions for named types).</summary>
    public IReadOnlyList<ITypeSymbol> ItemData { get; }

    /// <summary>The items property name (<c>ItemsSource</c> by default), not yet resolved on the base chain.</summary>
    public string ItemsProperty { get; }

    /// <summary>The source location of the <c>LLMsExport</c> attribute.</summary>
    public Location? Location { get; }
}

/// <summary>A declaration problem; the analyzer reports it with <see cref="DiagnosticId"/> at <see cref="Location"/>.</summary>
internal sealed class DeclarationProblem
{
    public DeclarationProblem(string diagnosticId, Location location, string messageArgument)
    {
        DiagnosticId = diagnosticId;
        Location = location;
        MessageArgument = messageArgument;
    }

    /// <summary><c>ATOMUIAGENT004</c> or <c>ATOMUIAGENT009</c>..<c>ATOMUIAGENT012</c>.</summary>
    public string DiagnosticId { get; }

    public Location Location { get; }

    /// <summary>
    /// 004: the group ID; 009: the attribute name (<c>LLMsExport</c>, …); 010 and 011: the target type; 012: <c>Type.Member</c>.
    /// </summary>
    public string MessageArgument { get; }
}
