using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>
/// Avalonia and annotation types resolved by metadata name for one compilation. A property is <c>null</c> when the
/// type is not referenced (or is ambiguous); contributors then skip the knowledge that depends on it.
/// </summary>
internal sealed class WellKnownTypes
{
    public WellKnownTypes(Compilation compilation)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }

        AvaloniaProperty = compilation.GetTypeByMetadataName("Avalonia.AvaloniaProperty");
        AvaloniaPropertyOfT = compilation.GetTypeByMetadataName("Avalonia.AvaloniaProperty`1");
        StyledProperty = compilation.GetTypeByMetadataName("Avalonia.StyledProperty`1");
        AttachedProperty = compilation.GetTypeByMetadataName("Avalonia.AttachedProperty`1");
        DirectPropertyBase = compilation.GetTypeByMetadataName("Avalonia.DirectPropertyBase`1");
        DataTemplate = compilation.GetTypeByMetadataName("Avalonia.Controls.Templates.IDataTemplate");
        Control = compilation.GetTypeByMetadataName("Avalonia.Controls.Control");
        ItemsControl = compilation.GetTypeByMetadataName("Avalonia.Controls.ItemsControl");
        RoutedEvent = compilation.GetTypeByMetadataName("Avalonia.Interactivity.RoutedEvent");
        RoutedEventOfT = compilation.GetTypeByMetadataName("Avalonia.Interactivity.RoutedEvent`1");
        ContentAttribute = compilation.GetTypeByMetadataName("Avalonia.Metadata.ContentAttribute");
        DependsOnAttribute = compilation.GetTypeByMetadataName("Avalonia.Metadata.DependsOnAttribute");
        XmlnsDefinitionAttribute = compilation.GetTypeByMetadataName("Avalonia.Metadata.XmlnsDefinitionAttribute");
        XmlnsPrefixAttribute = compilation.GetTypeByMetadataName("Avalonia.Metadata.XmlnsPrefixAttribute");
        PseudoClassesAttribute = compilation.GetTypeByMetadataName("Avalonia.Controls.Metadata.PseudoClassesAttribute");
        PseudoClasses = compilation.GetTypeByMetadataName("Avalonia.Controls.IPseudoClasses");
        TypeConverterAttribute = compilation.GetTypeByMetadataName("System.ComponentModel.TypeConverterAttribute");
        TemplatePartAttribute = compilation.GetTypeByMetadataName("Avalonia.Controls.Metadata.TemplatePartAttribute");
        LLMsExportAttribute = compilation.GetTypeByMetadataName("AtomUI.Tools.Agent.LLMsExportAttribute");
        LLMsExportDataTypesAttribute = compilation.GetTypeByMetadataName("AtomUI.Tools.Agent.LLMsExportDataTypesAttribute");
        LLMsExcludeAttribute = compilation.GetTypeByMetadataName("AtomUI.Tools.Agent.LLMsExcludeAttribute");
    }

    public INamedTypeSymbol? AvaloniaProperty { get; }

    /// <summary><c>Avalonia.AvaloniaProperty&lt;TValue&gt;</c>, the common base carrying the value type.</summary>
    public INamedTypeSymbol? AvaloniaPropertyOfT { get; }

    /// <summary><c>Avalonia.StyledProperty&lt;TValue&gt;</c>.</summary>
    public INamedTypeSymbol? StyledProperty { get; }

    /// <summary><c>Avalonia.AttachedProperty&lt;TValue&gt;</c> (derives from <see cref="StyledProperty"/>).</summary>
    public INamedTypeSymbol? AttachedProperty { get; }

    /// <summary><c>Avalonia.DirectPropertyBase&lt;TValue&gt;</c>, the base of <c>DirectProperty&lt;TOwner, TValue&gt;</c>.</summary>
    public INamedTypeSymbol? DirectPropertyBase { get; }

    /// <summary><c>Avalonia.Controls.Templates.IDataTemplate</c>.</summary>
    public INamedTypeSymbol? DataTemplate { get; }

    public INamedTypeSymbol? Control { get; }

    public INamedTypeSymbol? ItemsControl { get; }

    public INamedTypeSymbol? RoutedEvent { get; }

    /// <summary><c>Avalonia.Interactivity.RoutedEvent&lt;TEventArgs&gt;</c>, the routed events that carry an args type.</summary>
    public INamedTypeSymbol? RoutedEventOfT { get; }

    public INamedTypeSymbol? ContentAttribute { get; }

    public INamedTypeSymbol? DependsOnAttribute { get; }

    public INamedTypeSymbol? XmlnsDefinitionAttribute { get; }

    public INamedTypeSymbol? XmlnsPrefixAttribute { get; }

    public INamedTypeSymbol? PseudoClassesAttribute { get; }

    /// <summary><c>Avalonia.Controls.IPseudoClasses</c>, the type of <c>StyledElement.PseudoClasses</c>.</summary>
    public INamedTypeSymbol? PseudoClasses { get; }

    /// <summary><c>System.ComponentModel.TypeConverterAttribute</c>.</summary>
    public INamedTypeSymbol? TypeConverterAttribute { get; }

    public INamedTypeSymbol? TemplatePartAttribute { get; }

    public INamedTypeSymbol? LLMsExportAttribute { get; }

    public INamedTypeSymbol? LLMsExportDataTypesAttribute { get; }

    public INamedTypeSymbol? LLMsExcludeAttribute { get; }

    /// <summary><c>true</c> when <paramref name="attribute"/> is an instance of <paramref name="type"/>.</summary>
    public static bool Is(AttributeData attribute, INamedTypeSymbol? type)
        => type is not null && SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, type);

    /// <summary><c>true</c> when the symbol carries an attribute of <paramref name="type"/>.</summary>
    public static bool Has(ISymbol symbol, INamedTypeSymbol? type)
        => type is not null && symbol.GetAttributes().Any(a => Is(a, type));

    /// <summary>
    /// The first type in <paramref name="type"/>'s base chain (itself included) whose definition is
    /// <paramref name="definition"/>; <c>null</c> when none.
    /// </summary>
    public static INamedTypeSymbol? FindBase(ITypeSymbol? type, INamedTypeSymbol? definition)
    {
        if (definition is null)
        {
            return null;
        }

        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, definition))
            {
                return current;
            }
        }

        return null;
    }
}
