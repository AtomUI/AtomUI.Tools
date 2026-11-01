using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace AtomUI.Tools.Agent.SourceGeneration.Contributors;

/// <summary>
/// Pseudo classes (K23): the <c>[PseudoClasses]</c> values of the component and its base chain, de-duplicated and sorted by
/// name. A summary exists only when the attribute argument references a constant field that has a <c>&lt;summary&gt;</c>;
/// the nearest type with a summary wins, and within one type (e.g. across partial declarations) the ordinal-smallest one.
/// </summary>
internal sealed class PseudoClassContributor : IKnowledgeContributor
{
    public string Id => "builtin.pseudoclasses";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var compilation = context.Compilation;
        var types = new WellKnownTypes(compilation);
        if (types.PseudoClassesAttribute is null)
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

            var found = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var chainType in TypeChain.Of(type))
            {
                var declared = new Dictionary<string, string?>(StringComparer.Ordinal);
                foreach (var attribute in chainType.GetAttributes())
                {
                    if (!WellKnownTypes.Is(attribute, types.PseudoClassesAttribute))
                    {
                        continue;
                    }

                    var summaries = SummariesByName(attribute, compilation, context);
                    foreach (var name in Names(attribute))
                    {
                        summaries.TryGetValue(name, out var summary);
                        declared[name] = declared.TryGetValue(name, out var existing) ? Smaller(existing, summary) : summary;
                    }
                }

                foreach (var entry in declared)
                {
                    if (!found.TryGetValue(entry.Key, out var nearer) || (nearer is null && entry.Value is not null))
                    {
                        found[entry.Key] = entry.Value;
                    }
                }
            }

            component.PseudoClasses.AddRange(found.OrderBy(e => e.Key, StringComparer.Ordinal)
                                                  .Select(e => new PseudoClassKnowledge { Name = e.Key, Summary = e.Value }));
        }
    }

    /// <summary>The ordinal-smallest non-null summary; <c>null</c> only when both are.</summary>
    private static string? Smaller(string? x, string? y)
        => x is null ? y : y is null ? x : string.CompareOrdinal(x, y) <= 0 ? x : y;

    /// <summary>The non-empty pseudo class names passed to one <c>[PseudoClasses]</c>.</summary>
    internal static IEnumerable<string> Names(AttributeData attribute)
    {
        foreach (var argument in attribute.ConstructorArguments)
        {
            if (argument.Kind == TypedConstantKind.Array)
            {
                foreach (var value in argument.Values)
                {
                    if (value.Value is string { Length: > 0 } inner)
                    {
                        yield return inner;
                    }
                }
            }
            else if (argument.Value is string { Length: > 0 } name)
            {
                yield return name;
            }
        }
    }

    /// <summary>Constant field references found in the attribute's operation tree: constant value to the field's summary.</summary>
    private static Dictionary<string, string?> SummariesByName(AttributeData attribute, Compilation compilation, KnowledgeContext context)
    {
        var result = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (attribute.ApplicationSyntaxReference is not { } reference)
        {
            return result;
        }

        var syntax = reference.GetSyntax(context.CancellationToken);
        if (!compilation.ContainsSyntaxTree(syntax.SyntaxTree))
        {
            return result;
        }

        var model = compilation.GetSemanticModel(syntax.SyntaxTree);
        if (model.GetOperation(syntax, context.CancellationToken) is not { } operation)
        {
            return result;
        }

        foreach (var field in FieldReferences(operation))
        {
            if (field.ConstantValue is { HasValue: true, Value: string name }
                && DocComments.Summary(field.Field, context.ReferenceDocs) is { } summary)
            {
                result[name] = result.TryGetValue(name, out var existing) ? Smaller(existing, summary) : summary;
            }
        }

        return result;
    }

    private static IEnumerable<IFieldReferenceOperation> FieldReferences(IOperation operation)
    {
        if (operation is IFieldReferenceOperation self)
        {
            yield return self;
        }

        foreach (var child in operation.ChildOperations)
        {
            foreach (var nested in FieldReferences(child))
            {
                yield return nested;
            }
        }
    }
}
