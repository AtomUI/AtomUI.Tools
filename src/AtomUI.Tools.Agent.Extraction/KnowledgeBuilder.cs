using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Extraction;

/// <summary>Lets contributors add namespaced extensions to the assembled knowledge.</summary>
public sealed class KnowledgeBuilder
{
    public KnowledgeBuilder(KnowledgeDocument document) => Document = document;

    internal KnowledgeDocument Document { get; }

    internal ComponentKnowledge? FindComponent(string id)
        => Document.Components.FirstOrDefault(c => c.Id == id);

    public void AddExtensionDescriptor(ExtensionDescriptorKnowledge descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (string.IsNullOrWhiteSpace(descriptor.Namespace) || descriptor.Namespace.StartsWith("atomui.tools.", StringComparison.Ordinal)
            || descriptor.Scope is not ("document" or "component"))
        {
            throw new InvalidOperationException($"Invalid extension namespace or scope '{descriptor.Namespace}'/'{descriptor.Scope}'.");
        }

        if (Document.ExtensionDescriptors.Any(d => d.Namespace == descriptor.Namespace))
        {
            throw new InvalidOperationException($"Extension namespace '{descriptor.Namespace}' is already described.");
        }

        Document.ExtensionDescriptors.Add(descriptor);
    }

    public void AddDocumentExtension(ExtensionEntryKnowledge extension)
        => AddExtension(Document.Extensions, extension);

    public void AddComponentExtension(string componentId, ExtensionEntryKnowledge extension)
    {
        var component = FindComponent(componentId) ?? throw new InvalidOperationException($"Unknown component '{componentId}'.");
        AddExtension(component.Extensions, extension);
    }

    private static void AddExtension(List<ExtensionEntryKnowledge> entries, ExtensionEntryKnowledge extension)
    {
        ArgumentNullException.ThrowIfNull(extension);
        if (entries.Any(e => e.Namespace == extension.Namespace))
        {
            throw new InvalidOperationException($"Extension '{extension.Namespace}' is already present on this entry.");
        }

        entries.Add(extension);
    }

    internal void ValidateExtensions()
    {
        var descriptors = Document.ExtensionDescriptors.ToDictionary(d => d.Namespace, StringComparer.Ordinal);
        Validate(Document.Extensions, "document", descriptors);
        foreach (var component in Document.Components)
        {
            Validate(component.Extensions, "component", descriptors);
        }
    }

    private static void Validate(IEnumerable<ExtensionEntryKnowledge> extensions, string scope,
        IReadOnlyDictionary<string, ExtensionDescriptorKnowledge> descriptors)
    {
        foreach (var extension in extensions)
        {
            if (!descriptors.TryGetValue(extension.Namespace, out var descriptor) || descriptor.Scope != scope)
            {
                throw new InvalidOperationException($"Extension '{extension.Namespace}' has no '{scope}' descriptor.");
            }

            var fields = descriptor.Fields.ToDictionary(f => f.Name, StringComparer.Ordinal);
            if (extension.Fields.Any(f => !fields.TryGetValue(f.Name, out var definition) || f.Type != definition.Type))
            {
                throw new InvalidOperationException($"Extension '{extension.Namespace}' includes a field that does not match its descriptor.");
            }
        }
    }
}
