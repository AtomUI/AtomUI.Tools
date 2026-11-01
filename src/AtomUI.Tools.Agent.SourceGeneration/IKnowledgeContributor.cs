namespace AtomUI.Tools.Agent.SourceGeneration;

/// <summary>
/// Appends knowledge to the shared <see cref="KnowledgeBuilder"/>. Contributors run in a fixed order:
/// built-in generic contributors first, then the product contributors returned by
/// <see cref="AgentKnowledgeGenerator"/>.
/// </summary>
public interface IKnowledgeContributor
{
    string Id { get; }

    void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge);
}
