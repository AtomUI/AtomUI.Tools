using System.Diagnostics;

namespace AtomUI.Tools.Agent;

/// <summary>Exports a public type of this assembly as an AI-visible component.</summary>
[Conditional("ATOMUI_AGENT_KNOWLEDGE")]
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class LLMsExportAttribute : Attribute
{
    public LLMsExportAttribute(Type type, LLMsCategory category)
    {
        Type = type;
        Category = category;
    }

    public Type Type { get; }

    public LLMsCategory Category { get; }

    /// <summary>Optional in-product group, kebab-case.</summary>
    public string? Group { get; set; }

    public LLMsExportKind Kind { get; set; } = LLMsExportKind.Control;

    /// <summary>Data interfaces or POCO types accepted by the items property.</summary>
    public Type[] ItemData { get; set; } = Array.Empty<Type>();

    /// <summary>The property receiving <see cref="ItemData"/>, resolved along the base chain.</summary>
    public string ItemsProperty { get; set; } = "ItemsSource";
}
