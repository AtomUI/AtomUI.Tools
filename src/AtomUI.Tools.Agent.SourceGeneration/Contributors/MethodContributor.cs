using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Contributors;

/// <summary>
/// Method knowledge (K18) for every component emitted by <see cref="ComponentContributor"/>: public ordinary
/// non-override methods of source types in the component's base chain. Ordering follows <see cref="PropertyContributor"/>
/// (declaring type nearest first, then name); a method whose ID was already seen or excluded on a nearer type is skipped
/// (<see cref="NearestWins"/>, keyed by ID). Methods whose name the component's <c>LLMsExclude</c> declarations name are not
/// emitted.
/// </summary>
internal sealed class MethodContributor : IKnowledgeContributor
{
    private static readonly SymbolDisplayFormat SignatureFormat = new SymbolDisplayFormat(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters
                        | SymbolDisplayGenericsOptions.IncludeVariance
                        | SymbolDisplayGenericsOptions.IncludeTypeConstraints,
        memberOptions: SymbolDisplayMemberOptions.IncludeType
                       | SymbolDisplayMemberOptions.IncludeParameters,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType
                          | SymbolDisplayParameterOptions.IncludeName
                          | SymbolDisplayParameterOptions.IncludeDefaultValue
                          | SymbolDisplayParameterOptions.IncludeParamsRefOut,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes
                              | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public string Id => "builtin.methods";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var compilation = context.Compilation;
        foreach (var component in knowledge.Document.Components)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (TypeChain.FindSourceType(component.Id, compilation) is not { } type)
            {
                continue;
            }

            var excluded = context.Exports.ExcludedMemberNames(type);
            var ids = new NearestWins();
            foreach (var chainType in TypeChain.Of(type))
            {
                if (!SymbolIds.TryOf(chainType, compilation, out var declaredBy))
                {
                    break;
                }

                if (!TypeChain.IsSource(chainType, compilation))
                {
                    continue;
                }

                var declared = new List<MethodKnowledge>();
                var ignored = new HashSet<string>(StringComparer.Ordinal);
                foreach (var method in chainType.GetMembers().OfType<IMethodSymbol>())
                {
                    if (!IsCandidate(method) || !SymbolIds.TryDocId(method, out var id))
                    {
                        continue;
                    }

                    if (excluded.Contains(method.Name))
                    {
                        ignored.Add(id);
                        continue;
                    }

                    if (method.Parameters.Any(p => TypeNames.ContainsError(p.Type))
                        || TypeNames.ContainsError(method.ReturnType))
                    {
                        continue;
                    }

                    declared.Add(new MethodKnowledge
                    {
                        Id = id,
                        Name = method.Name,
                        Static = method.IsStatic,
                        Signature = method.ToDisplayString(SignatureFormat),
                        DeclaredBy = declaredBy,
                        Summary = DocComments.Summary(method, context.ReferenceDocs),
                    });
                }

                declared.Sort((x, y) =>
                {
                    var byName = string.CompareOrdinal(x.Name, y.Name);
                    return byName != 0 ? byName : string.CompareOrdinal(x.Id, y.Id);
                });
                component.Methods.AddRange(ids.Admit(declared, m => m.Id, ignored));
            }
        }
    }

    /// <summary>A public ordinary method that is not an override.</summary>
    internal static bool IsCandidate(IMethodSymbol method)
        => method.MethodKind == MethodKind.Ordinary && method.DeclaredAccessibility == Accessibility.Public && !method.IsOverride;
}
