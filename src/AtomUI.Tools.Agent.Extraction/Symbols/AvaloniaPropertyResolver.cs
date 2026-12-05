using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace AtomUI.Tools.Agent.Extraction.Symbols;

/// <summary>An Avalonia property field traced to its source registration.</summary>
internal sealed class ResolvedProperty
{
    public ResolvedProperty(string name, string kind, ITypeSymbol valueType, IFieldSymbol sourceField)
    {
        Name = name;
        Kind = kind;
        ValueType = valueType;
        SourceField = sourceField;
    }

    /// <summary>The registered name; the field name without the <c>Property</c> suffix when the registration is not visible.</summary>
    public string Name { get; }

    /// <summary><c>styled</c>, <c>direct</c> or <c>attached</c>, from the field type.</summary>
    public string Kind { get; }

    /// <summary>The property value type (from the field type, nullable annotations included).</summary>
    public ITypeSymbol ValueType { get; }

    /// <summary>The whitespace-normalized <c>defaultValue</c> argument of the registration; <c>null</c> when absent or not visible.</summary>
    public string? DefaultExpression { get; set; }

    /// <summary>The <c>defaultBindingMode</c> enum member name; <c>null</c> when not passed.</summary>
    public string? BindingMode { get; set; }

    public bool Inherits { get; set; }

    public ITypeSymbol? AttachedTargetType { get; set; }

    /// <summary><c>true</c> for a direct property registered (or added) without a setter.</summary>
    public bool ReadOnly { get; set; }

    /// <summary><c>true</c> when the <c>Register*</c> call was found in source; <c>false</c> for metadata or unrecognized initializers.</summary>
    public bool HasRegistration { get; set; }

    /// <summary>The field holding the source registration (the end of the <c>AddOwner</c> chain), as its definition.</summary>
    public IFieldSymbol SourceField { get; }

    /// <summary>Defaults given by <c>AddOwner&lt;TOwner&gt;(new StyledPropertyMetadata&lt;T&gt;(v))</c> along the chain, nearest first.</summary>
    public List<PropertyOverride> OwnerDefaults { get; } = new List<PropertyOverride>();
}

/// <summary>A default value applied for <see cref="Owner"/> and its subclasses.</summary>
internal sealed class PropertyOverride
{
    public PropertyOverride(IFieldSymbol sourceField, INamedTypeSymbol owner, string expression, int order)
    {
        SourceField = sourceField;
        Owner = owner;
        Expression = expression;
        Order = order;
    }

    /// <summary>The source registration field of the overridden property.</summary>
    public IFieldSymbol SourceField { get; }

    public INamedTypeSymbol Owner { get; }

    public string Expression { get; }

    /// <summary>Source position of the override within its declaring member.</summary>
    public int Order { get; }
}

/// <summary>
/// Traces Avalonia property fields to their registration with the semantic model (<c>IInvocationOperation</c>, arguments
/// matched by parameter name) and finds default value overrides in static constructors.
/// </summary>
internal static class AvaloniaPropertyResolver
{
    private const string PropertySuffix = "Property";

    public static ResolvedProperty? Resolve(IFieldSymbol field, Compilation compilation)
        => Resolve(field, compilation, new WellKnownTypes(compilation));

    public static ResolvedProperty? Resolve(IFieldSymbol field, Compilation compilation, WellKnownTypes types)
    {
        if (field is null)
        {
            throw new ArgumentNullException(nameof(field));
        }

        var kind = KindOf(field.Type, types);
        var valueType = WellKnownTypes.FindBase(field.Type, types.AvaloniaPropertyOfT)?.TypeArguments.FirstOrDefault();
        if (kind is null || valueType is null)
        {
            return null;
        }

        var current = field.OriginalDefinition;
        var visited = new HashSet<IFieldSymbol>(SymbolEqualityComparer.Default);
        var nearest = true;
        var readOnly = false;
        var ownerDefaults = new List<PropertyOverride>();
        IInvocationOperation? registration = null;
        while (visited.Add(current))
        {
            var invocation = InitializerInvocation(current, compilation);
            if (invocation is null)
            {
                break;
            }

            var method = invocation.TargetMethod;
            if (string.Equals(method.Name, "AddOwner", StringComparison.Ordinal)
                && Unwrap(invocation.Instance) is IFieldReferenceOperation receiver)
            {
                if (nearest && kind == "direct")
                {
                    readOnly = !HasSetter(invocation);
                }

                if (Argument(invocation, "metadata") is { } metadata
                    && MetadataDefault(metadata.Value) is { } ownerDefault
                    && method.TypeArguments.FirstOrDefault() is INamedTypeSymbol owner)
                {
                    ownerDefaults.Add(new PropertyOverride(field.OriginalDefinition, owner, ownerDefault, invocation.Syntax.SpanStart));
                }

                current = receiver.Field.OriginalDefinition;
                nearest = false;
                continue;
            }

            if (method.IsStatic && IsRegistration(method.Name))
            {
                if (nearest && string.Equals(method.Name, "RegisterDirect", StringComparison.Ordinal))
                {
                    readOnly = !HasSetter(invocation);
                }

                registration = invocation;
            }

            break;
        }

        var name = registration is not null && Argument(registration, "name")?.Value.ConstantValue is { HasValue: true, Value: string registered }
            ? registered
            : Stem(current.Name);
        var resolved = new ResolvedProperty(name, kind, valueType, current)
        {
            ReadOnly = readOnly,
            HasRegistration = registration is not null,
        };

        if (registration is not null)
        {
            if (Argument(registration, "defaultValue") is { } defaultValue)
            {
                resolved.DefaultExpression = SourceText(defaultValue.Syntax);
            }

            if (kind == "attached" && registration.TargetMethod is { Name: "RegisterAttached" } method &&
                SymbolEqualityComparer.Default.Equals(method.ContainingType, types.AvaloniaProperty))
            {
                for (var i = 0; i < method.TypeParameters.Length; i++)
                {
                    if (method.TypeParameters[i].Name == "THost")
                    {
                        resolved.AttachedTargetType = method.TypeArguments[i];
                        break;
                    }
                }
            }

            resolved.Inherits = Argument(registration, "inherits")?.Value.ConstantValue is { HasValue: true, Value: true };
            if (Argument(registration, "defaultBindingMode") is { } bindingMode)
            {
                resolved.BindingMode = EnumMemberName(bindingMode);
            }
        }

        // Re-key owner defaults to the source registration so they match static constructor overrides.
        foreach (var ownerDefault in ownerDefaults)
        {
            resolved.OwnerDefaults.Add(new PropertyOverride(current, ownerDefault.Owner, ownerDefault.Expression, ownerDefault.Order));
        }

        return resolved;
    }

    /// <summary>
    /// <c>&lt;Field&gt;.OverrideDefaultValue&lt;TOwner&gt;(v)</c> and <c>&lt;Field&gt;.OverrideMetadata&lt;TOwner&gt;(new StyledPropertyMetadata&lt;T&gt;(v))</c>
    /// calls in the static constructor of <paramref name="type"/> (source only), in source order.
    /// </summary>
    public static List<PropertyOverride> FindOverrides(INamedTypeSymbol type, Compilation compilation, WellKnownTypes types)
    {
        var result = new List<PropertyOverride>();
        foreach (var constructor in type.OriginalDefinition.StaticConstructors)
        {
            foreach (var reference in constructor.DeclaringSyntaxReferences)
            {
                var syntax = reference.GetSyntax();
                if (!compilation.ContainsSyntaxTree(syntax.SyntaxTree))
                {
                    continue;
                }

                var body = compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax);
                if (body is null)
                {
                    continue;
                }

                foreach (var invocation in body.DescendantsAndSelf().OfType<IInvocationOperation>())
                {
                    if (TryReadOverride(invocation, compilation, types) is { } found)
                    {
                        result.Add(found);
                    }
                }
            }
        }

        result.Sort((x, y) => x.Order.CompareTo(y.Order));
        return result;
    }

    private static PropertyOverride? TryReadOverride(IInvocationOperation invocation, Compilation compilation, WellKnownTypes types)
    {
        var method = invocation.TargetMethod;
        if (!method.IsGenericMethod
            || method.TypeArguments.Length != 1
            || method.TypeArguments[0] is not INamedTypeSymbol owner
            || Unwrap(invocation.Instance) is not IFieldReferenceOperation receiver
            || WellKnownTypes.FindBase(method.ContainingType, types.AvaloniaProperty) is null)
        {
            return null;
        }

        string? expression = null;
        if (string.Equals(method.Name, "OverrideDefaultValue", StringComparison.Ordinal))
        {
            expression = Argument(invocation, "defaultValue") is { } value ? SourceText(value.Syntax) : null;
        }
        else if (string.Equals(method.Name, "OverrideMetadata", StringComparison.Ordinal))
        {
            expression = Argument(invocation, "metadata") is { } metadata ? MetadataDefault(metadata.Value) : null;
        }

        if (expression is null || Resolve(receiver.Field, compilation, types) is not { } resolved)
        {
            return null;
        }

        return new PropertyOverride(resolved.SourceField, owner, expression, invocation.Syntax.SpanStart);
    }

    private static string? KindOf(ITypeSymbol type, WellKnownTypes types)
    {
        if (WellKnownTypes.FindBase(type, types.AttachedProperty) is not null)
        {
            return "attached";
        }

        if (WellKnownTypes.FindBase(type, types.StyledProperty) is not null)
        {
            return "styled";
        }

        return WellKnownTypes.FindBase(type, types.DirectPropertyBase) is not null ? "direct" : null;
    }

    private static bool IsRegistration(string name)
        => string.Equals(name, "Register", StringComparison.Ordinal)
           || string.Equals(name, "RegisterAttached", StringComparison.Ordinal)
           || string.Equals(name, "RegisterDirect", StringComparison.Ordinal);

    private static IInvocationOperation? InitializerInvocation(IFieldSymbol field, Compilation compilation)
    {
        foreach (var reference in field.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not VariableDeclaratorSyntax { Initializer: { } initializer }
                || !compilation.ContainsSyntaxTree(initializer.SyntaxTree))
            {
                continue;
            }

            var operation = compilation.GetSemanticModel(initializer.SyntaxTree).GetOperation(initializer.Value);
            return Unwrap(operation) as IInvocationOperation;
        }

        return null;
    }

    private static IOperation? Unwrap(IOperation? operation)
    {
        while (true)
        {
            switch (operation)
            {
                case IConversionOperation conversion:
                    operation = conversion.Operand;
                    break;
                case IParenthesizedOperation parenthesized:
                    operation = parenthesized.Operand;
                    break;
                default:
                    return operation;
            }
        }
    }

    /// <summary>The explicitly passed argument bound to parameter <paramref name="name"/>; <c>null</c> when omitted.</summary>
    private static IArgumentOperation? Argument(IInvocationOperation invocation, string name)
        => Argument(invocation.Arguments, name);

    private static IArgumentOperation? Argument(IEnumerable<IArgumentOperation> arguments, string name)
        => arguments.FirstOrDefault(a => a.ArgumentKind != ArgumentKind.DefaultValue
                                         && a.Parameter is not null
                                         && string.Equals(a.Parameter.Name, name, StringComparison.Ordinal));

    private static bool HasSetter(IInvocationOperation invocation)
        => Argument(invocation, "setter") is { } setter
           && !(Unwrap(setter.Value)?.ConstantValue is { HasValue: true, Value: null });

    /// <summary>The <c>defaultValue</c> argument of a <c>new StyledPropertyMetadata&lt;T&gt;(...)</c> expression.</summary>
    private static string? MetadataDefault(IOperation value)
        => Unwrap(value) is IObjectCreationOperation creation && Argument(creation.Arguments, "defaultValue") is { } defaultValue
            ? SourceText(defaultValue.Syntax)
            : null;

    private static string EnumMemberName(IArgumentOperation argument)
    {
        if (argument.Value.ConstantValue is { HasValue: true } constant && argument.Parameter?.Type is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
        {
            foreach (var member in enumType.GetMembers().OfType<IFieldSymbol>())
            {
                if (member.HasConstantValue && Equals(member.ConstantValue, constant.Value))
                {
                    return member.Name;
                }
            }
        }

        return Unwrap(argument.Value) is IFieldReferenceOperation field ? field.Field.Name : SourceText(argument.Syntax);
    }

    internal static string Stem(string fieldName)
        => fieldName.Length > PropertySuffix.Length && fieldName.EndsWith(PropertySuffix, StringComparison.Ordinal)
            ? fieldName.Substring(0, fieldName.Length - PropertySuffix.Length)
            : fieldName;

    /// <summary>
    /// The argument expression as written, with comments dropped and every run of whitespace between tokens reduced to
    /// one space (token text, e.g. string literals, is kept verbatim).
    /// </summary>
    internal static string SourceText(SyntaxNode node)
    {
        if (node is ArgumentSyntax argument)
        {
            node = argument.Expression;
        }

        var builder = new StringBuilder();
        var previousHadTrailingTrivia = false;
        var first = true;
        foreach (var token in node.DescendantTokens())
        {
            if (!first && (previousHadTrailingTrivia || token.HasLeadingTrivia))
            {
                builder.Append(' ');
            }

            builder.Append(token.Text);
            previousHadTrailingTrivia = token.HasTrailingTrivia;
            first = false;
        }

        return builder.ToString();
    }
}
