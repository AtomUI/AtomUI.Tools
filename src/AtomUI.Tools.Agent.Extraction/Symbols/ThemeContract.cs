using AtomUI.Tools.Agent.Extraction.Rules;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Symbols;

internal sealed class ThemeContract
{
    private const string Prefix = "AtomUIAgent.Theme.";
    private const string Version = "ContractVersion";
    private const string Snapshot = "TokenSnapshotProvider";

    public const string SemanticPart = "SemanticPartAttribute";
    public const string ControlToken = "ControlTokenAttribute";
    public const string GlobalToken = "GlobalTokenAttribute";
    public const string TokenLayer = "TokenLayerAttribute";
    public const string TokenRoot = "TokenRootType";
    public const string TokenExtension = "TokenResourceExtension";
    public const string GlobalKind = "GlobalTokenKindType";

    private static readonly string[] StaticTokenRoles = [ControlToken, GlobalToken, TokenLayer, TokenRoot];
    private static readonly string[] ReferenceRoles = [TokenExtension, GlobalKind];
    private static readonly string[] KnownTypes = [SemanticPart, .. StaticTokenRoles, .. ReferenceRoles];
    private readonly List<ThemeProvider> _providers = [];
    private readonly List<Diagnostic> _diagnostics = [];

    public bool HasSnapshotDeclaration { get; private set; }

    public IReadOnlyList<ThemeProvider> Providers => _providers;
    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    public static ThemeContract Read(Compilation compilation, CancellationToken cancellationToken)
    {
        var contract = new ThemeContract();
        var metadata = compilation.GetTypeByMetadataName("System.Reflection.AssemblyMetadataAttribute");
        foreach (var assembly in Assemblies(compilation))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mappings = new Dictionary<string, (string Value, Location Location)>(StringComparer.Ordinal);
            var duplicate = false;
            foreach (var attribute in assembly.GetAttributes())
            {
                if (!WellKnownTypes.Is(attribute, metadata) || attribute.ConstructorArguments.Length != 2
                    || attribute.ConstructorArguments[0].Value is not string key || !key.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var location = attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation() ?? Location.None;
                var role = key[Prefix.Length..];
                if (!mappings.TryAdd(role, (attribute.ConstructorArguments[1].Value as string ?? "", location)))
                {
                    contract.Report(AgentDiagnostics.InvalidThemeMapping, assembly, location, $"duplicate '{role}' mapping");
                    duplicate = true;
                }
            }

            contract.HasSnapshotDeclaration |= mappings.ContainsKey(Snapshot);
            if (mappings.Count == 0 || duplicate)
            {
                continue;
            }

            if (!mappings.TryGetValue(Version, out var version) || version.Value != "1")
            {
                contract.Report(AgentDiagnostics.InvalidThemeMapping, assembly, version.Location ?? mappings.Values.First().Location,
                    version.Value is null ? "missing ContractVersion" : $"unsupported ContractVersion '{version.Value}'");
                continue;
            }

            var roles = new Dictionary<string, INamedTypeSymbol>(StringComparer.Ordinal);
            foreach (var (role, mapping) in mappings)
            {
                if (role == Version)
                {
                    continue;
                }

                if (role == Snapshot)
                {
                    contract.CheckSnapshot(assembly, compilation, mapping.Value, mapping.Location);
                    continue;
                }

                var type = KnownTypes.Contains(role, StringComparer.Ordinal) ? assembly.GetTypeByMetadataName(mapping.Value) : null;
                if (type is null)
                {
                    contract.Report(AgentDiagnostics.InvalidThemeMapping, assembly, mapping.Location, $"could not resolve '{role}' to '{mapping.Value}'");
                }
                else if (!HasExpectedShape(compilation, role, type))
                {
                    contract.Report(AgentDiagnostics.InvalidThemeShape, assembly, mapping.Location,
                        $"'{role}' type '{mapping.Value}' does not meet the role contract");
                }
                else
                {
                    roles.Add(role, type);
                }
            }

            // A bad role must not supply partial facts to a group that depends on it.
            CheckGroup(StaticTokenRoles);
            CheckGroup(ReferenceRoles);
            contract._providers.Add(new ThemeProvider(roles));

            void CheckGroup(string[] group)
            {
                if (!group.Any(mappings.ContainsKey) || group.All(roles.ContainsKey))
                {
                    return;
                }

                foreach (var role in group)
                {
                    if (!mappings.ContainsKey(role))
                    {
                        contract.Report(AgentDiagnostics.InvalidThemeMapping, assembly, version.Location, $"missing required '{role}' mapping");
                    }

                    roles.Remove(role);
                }
            }
        }

        return contract;
    }

    public static IEnumerable<IAssemblySymbol> Assemblies(Compilation compilation)
        => compilation.SourceModule.ReferencedAssemblySymbols.Append(compilation.Assembly)
                      .Distinct<IAssemblySymbol>(SymbolEqualityComparer.Default)
                      .OrderBy(assembly => assembly.Identity.ToString(), StringComparer.Ordinal);

    public static IEnumerable<INamedTypeSymbol> Types(INamespaceOrTypeSymbol container, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var type in container.GetTypeMembers())
        {
            yield return type;
            foreach (var nested in Types(type, cancellationToken))
            {
                yield return nested;
            }
        }

        if (container is INamespaceSymbol ns)
        {
            foreach (var child in ns.GetNamespaceMembers())
            {
                foreach (var type in Types(child, cancellationToken))
                {
                    yield return type;
                }
            }
        }
    }

    public static string? EnumName(TypedConstant constant)
        => (constant.Type as INamedTypeSymbol)?.GetMembers().OfType<IFieldSymbol>()
            .FirstOrDefault(field => field.HasConstantValue && Equals(field.ConstantValue, constant.Value))?.Name;

    private void CheckSnapshot(IAssemblySymbol assembly, Compilation compilation, string value, Location location)
    {
        var separator = value.IndexOf("::", StringComparison.Ordinal);
        var methods = separator > 0
            ? assembly.GetTypeByMetadataName(value[..separator])?.GetMembers(value[(separator + 2)..]).OfType<IMethodSymbol>().ToArray()
            : null;
        if (methods is not { Length: > 0 })
        {
            Report(AgentDiagnostics.InvalidThemeMapping, assembly, location, $"could not resolve '{Snapshot}' to '{value}'");
            return;
        }

        var list = compilation.GetTypeByMetadataName("System.Collections.Generic.IReadOnlyList`1");
        var runtimeAssembly = compilation.GetTypeByMetadataName("System.Reflection.Assembly");
        if (list is null || runtimeAssembly is null || !methods.Any(m => m.IsStatic && m.DeclaredAccessibility == Accessibility.Public
            && !m.IsGenericMethod && m.ReturnType.SpecialType == SpecialType.System_String
            && m.Parameters.Length == 1 && m.Parameters[0].RefKind == RefKind.None
            && SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, list.Construct(runtimeAssembly))))
        {
            Report(AgentDiagnostics.InvalidThemeShape, assembly, location, $"'{Snapshot}' method '{value}' has an invalid signature");
        }
    }

    private void Report(DiagnosticDescriptor descriptor, IAssemblySymbol assembly, Location location, string message)
        => _diagnostics.Add(Diagnostic.Create(descriptor, location, assembly.Identity.ToString(), message));

    private static bool HasExpectedShape(Compilation compilation, string role, INamedTypeSymbol type) => role switch
    {
        SemanticPart => HasAttributeUsage(compilation, type, AttributeTargets.Class, allowMultiple: true) && IsSemanticPart(compilation, type),
        ControlToken or GlobalToken => HasAttributeUsage(compilation, type, AttributeTargets.Class),
        TokenLayer => HasAttributeUsage(compilation, type, AttributeTargets.Property)
            && type.InstanceConstructors.Any(ctor => ctor.Parameters.Length > 0 && HasEnumNames(ctor.Parameters[0].Type, "Seed", "Map", "Alias")),
        TokenRoot => type.TypeKind == TypeKind.Class,
        TokenExtension => type.TypeKind == TypeKind.Class && type.Arity == 1
            && WellKnownTypes.FindBase(type, compilation.GetTypeByMetadataName("Avalonia.Markup.Xaml.MarkupExtension")) is not null,
        GlobalKind => type.TypeKind == TypeKind.Enum,
        _ => false,
    };

    private static bool IsSemanticPart(Compilation compilation, INamedTypeSymbol type)
    {
        var properties = TypeChain.Of(type).SelectMany(t => t.GetMembers().OfType<IPropertySymbol>()).ToLookup(p => p.Name);
        bool Matches(string name, Func<ITypeSymbol, bool> predicate) => properties[name].All(p => predicate(p.Type));
        bool Text(ITypeSymbol symbol) => symbol.SpecialType == SpecialType.System_String;
        bool Boolean(ITypeSymbol symbol) => symbol.SpecialType == SpecialType.System_Boolean;

        return (type.InstanceConstructors.Any(c => c.Parameters.FirstOrDefault()?.Type.SpecialType == SpecialType.System_String)
                || properties["Name"].Any(p => Text(p.Type)))
            && Matches("Name", Text) && Matches("SelectorClass", Text) && Matches("Since", Text)
            && Matches("CrossVisualRoot", Boolean) && Matches("RuntimeCreated", Boolean)
            && Matches("ContractType", symbol => SymbolEqualityComparer.Default.Equals(symbol, compilation.GetTypeByMetadataName("System.Type")))
            && Matches("Cardinality", symbol => HasEnumNames(symbol, "Single", "Optional", "Multiple"))
            && Matches("Customization", symbol => HasEnumNames(symbol, "Root", "Selector", "SelectorAndTheme"));
    }

    private static bool HasEnumNames(ITypeSymbol type, params string[] names) =>
        type.TypeKind == TypeKind.Enum && names.All(n => type.GetMembers(n).OfType<IFieldSymbol>().Any(f => f.HasConstantValue));

    private static bool HasAttributeUsage(Compilation compilation, INamedTypeSymbol type, AttributeTargets expected, bool allowMultiple = false)
    {
        if (WellKnownTypes.FindBase(type, compilation.GetTypeByMetadataName("System.Attribute")) is null)
        {
            return false;
        }

        var usageType = compilation.GetTypeByMetadataName("System.AttributeUsageAttribute");
        var usage = TypeChain.Of(type).SelectMany(t => t.GetAttributes()).FirstOrDefault(a => WellKnownTypes.Is(a, usageType));
        if (usage is null)
        {
            return !allowMultiple;
        }

        return usage.ConstructorArguments.FirstOrDefault().Value is int flags && (flags & (int)expected) != 0
            && (!allowMultiple || usage.NamedArguments.Any(a => a.Key == "AllowMultiple" && a.Value.Value is true));
    }
}

internal sealed class ThemeProvider(IReadOnlyDictionary<string, INamedTypeSymbol> roles)
{
    public INamedTypeSymbol? Type(string role) => roles.TryGetValue(role, out var type) ? type : null;

    public INamedTypeSymbol? TokenEnum(INamedTypeSymbol type)
        => Type(ThemeContract.TokenExtension) is { } extensionType
           && WellKnownTypes.FindBase(type, extensionType) is { } closed
           && closed.TypeArguments.SingleOrDefault() is INamedTypeSymbol { TypeKind: TypeKind.Enum } tokenEnum
            ? tokenEnum
            : null;
}
