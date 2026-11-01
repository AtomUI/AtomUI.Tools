using System.Collections.Concurrent;
using System.Collections.Immutable;
using AtomUI.Tools.Agent.SourceGeneration.Contributors;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AtomUI.Tools.Agent.SourceGeneration.Analyzers;

/// <summary>
/// Documentation rules: <c>ATOMUIAGENT001</c> (members of exported components and exported data types),
/// <c>ATOMUIAGENT002</c> (members of public enums not excluded by <c>LLMsExclude</c>) and <c>ATOMUIAGENT007</c>
/// (<c>[TypeConverter]</c> types). Members excluded by <c>LLMsExclude</c> are matched by logical name as the extractors do
/// (<see cref="ExportDeclarations.ExcludedMemberNames"/>, <see cref="ExportMemberNames"/>) and are not checked. A member counts as
/// documented when the extractors would find a summary for it: its own <c>&lt;summary&gt;</c>, a resolvable
/// <c>&lt;inheritdoc/&gt;</c>, the documentation an override inherits, or, for an Avalonia property or routed event wrapper,
/// the summary of its field. Members are those the extractors emit: for a component, its source base types are walked too.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AgentDocumentationAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        AgentDiagnostics.MissingMemberSummary,
        AgentDiagnostics.MissingEnumMemberSummary,
        AgentDiagnostics.MissingTypeConverterExample);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (!AgentDiagnostics.IsEnabled(start.Options))
            {
                return;
            }

            var types = new WellKnownTypes(start.Compilation);
            var exports = ExportDeclarations.Read(start.Compilation, types, start.CancellationToken);
            // The same ReferenceDocs as the generator, so <inheritdoc/> into referenced assemblies resolves as in the manifest.
            var referenceDocs = XmlDocIndex.SelectReferenceDocs(start.Options.AdditionalFiles, start.Options.AnalyzerConfigOptionsProvider);
            var docs = new XmlDocIndex(start.Compilation, referenceDocs, start.CancellationToken);
            // Members of a shared source base type are reached from every component deriving from it: report them once.
            var reported = new ConcurrentDictionary<ISymbol, byte>(SymbolEqualityComparer.Default);
            start.RegisterSymbolAction(symbol => AnalyzeType(symbol, types, exports, docs, reported), SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(
        SymbolAnalysisContext context,
        WellKnownTypes types,
        ExportDeclarations exports,
        XmlDocIndex docs,
        ConcurrentDictionary<ISymbol, byte> reported)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!ComponentContributor.IsPublicApi(type))
        {
            return;
        }

        if (type.TypeKind == TypeKind.Enum && !exports.IsTypeExcluded(type))
        {
            AnalyzeEnum(context, type, exports.ExcludedMemberNames(type), docs);
        }

        if (WellKnownTypes.Has(type, types.TypeConverterAttribute) && !HasRemarksExample(type))
        {
            AgentDiagnostics.Report(context.ReportDiagnostic, AgentDiagnostics.MissingTypeConverterExample, type, type.Name);
        }

        if (exports.FindComponent(type) is not null)
        {
            var compilation = context.Compilation;
            var chain = TypeChain.Of(type).TakeWhile(t => TypeChain.IsSource(t, compilation));
            AnalyzeMembers(context, chain, exports.ExcludedMemberNames(type), types, docs, reported);
        }
        else if (exports.IsDataType(type))
        {
            AnalyzeMembers(context, new[] { type }, exports.ExcludedMemberNames(type), types, docs, reported);
        }
    }

    private static void AnalyzeEnum(SymbolAnalysisContext context, INamedTypeSymbol type, ISet<string> excluded, XmlDocIndex docs)
    {
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.HasConstantValue
                && !field.IsImplicitlyDeclared
                && !excluded.Contains(field.Name)
                && DocComments.Summary(field, docs) is null)
            {
                AgentDiagnostics.Report(context.ReportDiagnostic, AgentDiagnostics.MissingEnumMemberSummary, field, field.Name, type.Name);
            }
        }
    }

    private static bool HasRemarksExample(INamedTypeSymbol type)
        => DocComments.OwnDocumentation(type) is { } documentation
           && documentation.Elements("remarks").Any(remarks => remarks.Descendants("example").Any());

    /// <summary>
    /// The members the extractors would emit for the type, walked like the member contributors: a component and its source
    /// base types nearest first, a data type alone, with the shared <see cref="NearestWins"/> rule per member kind; members
    /// whose logical name is in <paramref name="excluded"/> claim their key and are not checked. A member is reported once
    /// (at its own location) even when several components share the base type that declares it.
    /// </summary>
    private static void AnalyzeMembers(
        SymbolAnalysisContext context,
        IEnumerable<INamedTypeSymbol> chain,
        ISet<string> excluded,
        WellKnownTypes types,
        XmlDocIndex docs,
        ConcurrentDictionary<ISymbol, byte> reported)
    {
        var compilation = context.Compilation;
        var properties = new NearestWins();
        var events = new NearestWins();
        var methods = new NearestWins();
        foreach (var chainType in chain)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var type = chainType.OriginalDefinition;
            var ignored = new HashSet<string>(StringComparer.Ordinal);
            ReportUndocumented(context, properties.Admit(PropertyUnits(type, compilation, types, docs, excluded, ignored), u => u.Key, ignored), reported);

            ignored = new HashSet<string>(StringComparer.Ordinal);
            ReportUndocumented(context, events.Admit(EventUnits(type, compilation, types, docs, excluded, ignored), u => u.Key, ignored), reported);

            ignored = new HashSet<string>(StringComparer.Ordinal);
            ReportUndocumented(context, methods.Admit(MethodUnits(type, docs, excluded, ignored), u => u.Key, ignored), reported);
        }
    }

    /// <summary>
    /// Avalonia property fields (described through a public wrapper when there is one, the field summary as fallback) and
    /// plain public instance properties that do not wrap an Avalonia property.
    /// </summary>
    private static List<MemberUnit> PropertyUnits(
        INamedTypeSymbol type,
        Compilation compilation,
        WellKnownTypes types,
        XmlDocIndex docs,
        ISet<string> excluded,
        HashSet<string> ignored)
    {
        var units = new List<MemberUnit>();
        var avaloniaNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (!field.IsStatic
                || !field.IsReadOnly
                || field.DeclaredAccessibility != Accessibility.Public
                || field.IsImplicitlyDeclared
                || AvaloniaPropertyResolver.Resolve(field, compilation, types) is not { } resolved)
            {
                continue;
            }

            avaloniaNames.Add(resolved.Name);
            var wrapper = PropertyContributor.FindWrapper(type, resolved.Name);
            if (wrapper is not null && wrapper.DeclaredAccessibility != Accessibility.Public)
            {
                wrapper = null;
            }

            if (excluded.Contains(resolved.Name) || ExportMemberNames.Of(field, types).Any(excluded.Contains))
            {
                ignored.Add(resolved.Name);
            }
            else
            {
                units.Add(Unit(resolved.Name, (ISymbol?)wrapper ?? field, field, docs));
            }
        }

        foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
        {
            if (property.IsImplicitlyDeclared || !PropertyContributor.IsPublicInstance(property) || avaloniaNames.Contains(property.Name))
            {
                continue;
            }

            if (excluded.Contains(property.Name))
            {
                ignored.Add(property.Name);
            }
            else
            {
                units.Add(Unit(property.Name, property, null, docs));
            }
        }

        return Sorted(units);
    }

    /// <summary>Routed events carrying an args type (wrapper-less ones at their field) and plain CLR events.</summary>
    private static List<MemberUnit> EventUnits(
        INamedTypeSymbol type,
        Compilation compilation,
        WellKnownTypes types,
        XmlDocIndex docs,
        ISet<string> excluded,
        HashSet<string> ignored)
    {
        var units = new List<MemberUnit>();
        var routedNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in EventContributor.RoutedFields(type, types))
        {
            if (field.IsImplicitlyDeclared || EventContributor.RoutedArgs(field, types) is null)
            {
                continue;
            }

            var name = EventContributor.RoutedName(field, compilation);
            routedNames.Add(name);
            var wrapper = EventContributor.FindWrapper(type, name);
            if (excluded.Contains(name) || ExportMemberNames.Of(field, types).Any(excluded.Contains))
            {
                ignored.Add(name);
            }
            else
            {
                units.Add(Unit(name, (ISymbol?)wrapper ?? field, field, docs));
            }
        }

        foreach (var @event in type.GetMembers().OfType<IEventSymbol>())
        {
            if (@event.IsImplicitlyDeclared || !EventContributor.IsPlainEvent(@event, routedNames))
            {
                continue;
            }

            if (excluded.Contains(@event.Name))
            {
                ignored.Add(@event.Name);
            }
            else
            {
                units.Add(Unit(@event.Name, @event, null, docs));
            }
        }

        return Sorted(units);
    }

    /// <summary>Public ordinary non-override methods, keyed by ID and excluded by name as in <see cref="MethodContributor"/>.</summary>
    private static List<MemberUnit> MethodUnits(INamedTypeSymbol type, XmlDocIndex docs, ISet<string> excluded, HashSet<string> ignored)
    {
        var units = new List<MemberUnit>();
        foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
        {
            if (method.IsImplicitlyDeclared || !MethodContributor.IsCandidate(method) || !SymbolIds.TryDocId(method, out var id))
            {
                continue;
            }

            if (excluded.Contains(method.Name))
            {
                ignored.Add(id);
            }
            else
            {
                units.Add(Unit(id, method, null, docs));
            }
        }

        return Sorted(units);
    }

    /// <summary>A member as the extractor describes it: documented by its own summary or, for a wrapper, by its field's.</summary>
    private static MemberUnit Unit(string key, ISymbol member, IFieldSymbol? backingField, XmlDocIndex docs)
        => new MemberUnit(
            key,
            member,
            DocComments.Summary(member, docs) is not null
            || (backingField is not null && DocComments.Summary(backingField, docs) is not null));

    private static List<MemberUnit> Sorted(List<MemberUnit> units)
    {
        units.Sort((x, y) =>
        {
            var byKey = string.CompareOrdinal(x.Key, y.Key);
            return byKey != 0
                ? byKey
                : string.CompareOrdinal(x.Member.GetDocumentationCommentId(), y.Member.GetDocumentationCommentId());
        });
        return units;
    }

    private static void ReportUndocumented(SymbolAnalysisContext context, List<MemberUnit> units, ConcurrentDictionary<ISymbol, byte> reported)
    {
        foreach (var unit in units)
        {
            if (!unit.Documented && reported.TryAdd(unit.Member.OriginalDefinition, 0))
            {
                AgentDiagnostics.Report(
                    context.ReportDiagnostic,
                    AgentDiagnostics.MissingMemberSummary,
                    unit.Member,
                    unit.Member.Name,
                    unit.Member.ContainingType.Name);
            }
        }
    }

    private sealed class MemberUnit
    {
        public MemberUnit(string key, ISymbol member, bool documented)
        {
            Key = key;
            Member = member;
            Documented = documented;
        }

        public string Key { get; }

        public ISymbol Member { get; }

        public bool Documented { get; }
    }
}
