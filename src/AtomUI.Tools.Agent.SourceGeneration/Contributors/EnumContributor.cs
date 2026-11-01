using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Contributors;

/// <summary>
/// Enums (K20): every enum (<c>Nullable&lt;T&gt;</c> unwrapped, referenced assemblies included) that is the type of an emitted
/// component property, a component method parameter or a data type property. Types are collected from the symbols behind the
/// ids contributed so far. Enums excluded by <c>LLMsExclude(typeof(T))</c> and enum members excluded by
/// <c>LLMsExclude(typeof(T), member)</c> are left out. Members keep declaration order; enums
/// are ordered by id.
/// </summary>
internal sealed class EnumContributor : IKnowledgeContributor
{
    public string Id => "builtin.enums";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var compilation = context.Compilation;
        var types = new WellKnownTypes(compilation);
        var flags = compilation.GetTypeByMetadataName("System.FlagsAttribute");
        var enums = new Dictionary<string, INamedTypeSymbol>(StringComparer.Ordinal);

        void Add(ITypeSymbol? type)
        {
            if (type is INamedTypeSymbol { IsGenericType: true, ConstructedFrom.SpecialType: SpecialType.System_Nullable_T } nullable)
            {
                type = nullable.TypeArguments[0];
            }

            if (type is INamedTypeSymbol { TypeKind: TypeKind.Enum } named
                && ComponentContributor.IsPublicApi(named)
                && !context.Exports.IsTypeExcluded(named)
                && SymbolIds.TryOf(named, compilation, out var id))
            {
                enums[id] = named;
            }
        }

        foreach (var component in knowledge.Document.Components)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            foreach (var property in component.Properties)
            {
                Add(PropertyType(property.Id, compilation, types));
            }

            foreach (var method in component.Methods)
            {
                if (SymbolFor(method.Id, compilation) is IMethodSymbol symbol)
                {
                    foreach (var parameter in symbol.Parameters)
                    {
                        Add(parameter.Type);
                    }
                }
            }
        }

        foreach (var dataType in knowledge.Document.DataTypes)
        {
            foreach (var property in dataType.Properties)
            {
                Add(PropertyType(property.Id, compilation, types));
            }
        }

        var result = new List<EnumKnowledge>();
        foreach (var entry in enums.OrderBy(e => e.Key, StringComparer.Ordinal))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            result.Add(Describe(entry.Key, entry.Value, flags, context));
        }

        knowledge.Document.Enums.AddRange(result);
    }

    private static EnumKnowledge Describe(string id, INamedTypeSymbol type, INamedTypeSymbol? flags, KnowledgeContext context)
    {
        var excluded = context.Exports.ExcludedMemberNames(type);
        var knowledge = new EnumKnowledge
        {
            Id = id,
            Name = type.Name,
            Namespace = type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString(),
            Flags = WellKnownTypes.Has(type, flags),
            Summary = DocComments.Summary(type, context.ReferenceDocs),
        };

        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (!field.HasConstantValue
                || field.ConstantValue is null
                || excluded.Contains(field.Name)
                || !SymbolIds.TryDocId(field, out var memberId))
            {
                continue;
            }

            knowledge.Members.Add(new EnumMemberKnowledge
            {
                Id = memberId,
                Name = field.Name,
                Value = ToInt64(field.ConstantValue),
                Summary = DocComments.Summary(field, context.ReferenceDocs),
            });
        }

        return knowledge;
    }

    /// <summary>Unchecked conversion: a <c>ulong</c> above <c>long.MaxValue</c> wraps to a negative number.</summary>
    private static long ToInt64(object value)
        => value switch
        {
            ulong unsigned => unchecked((long)unsigned),
            long signed => signed,
            _ => Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture),
        };

    private static ISymbol? SymbolFor(string id, Compilation compilation)
        => DocumentationCommentId.GetFirstSymbolForDeclarationId(id, compilation);

    /// <summary>The value type behind a property id: a CLR property's type, or an Avalonia property field's value type.</summary>
    private static ITypeSymbol? PropertyType(string id, Compilation compilation, WellKnownTypes types)
        => SymbolFor(id, compilation) switch
        {
            IPropertySymbol property => property.Type,
            IFieldSymbol field => AvaloniaPropertyResolver.Resolve(field, compilation, types)?.ValueType,
            _ => null,
        };
}
