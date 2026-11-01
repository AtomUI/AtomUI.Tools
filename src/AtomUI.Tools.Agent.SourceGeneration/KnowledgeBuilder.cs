using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.SourceGeneration;

/// <summary>The knowledge document under construction, shared by all contributors of one run.</summary>
public sealed class KnowledgeBuilder
{
    public KnowledgeBuilder(KnowledgeDocument document)
    {
        Document = document ?? throw new ArgumentNullException(nameof(document));
    }

    public KnowledgeDocument Document { get; }

    public ComponentKnowledge? FindComponent(string id)
    {
        foreach (var component in Document.Components)
        {
            if (string.Equals(component.Id, id, StringComparison.Ordinal))
            {
                return component;
            }
        }

        return null;
    }
}
