namespace AtomUI.Tools.Agent.Extraction.Contributors;

internal sealed class TokenContributor : IKnowledgeContributor
{
    public string Id => "builtin.tokens";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var catalog = context.Tokens;
        foreach (var (componentId, tokens) in catalog.Sets.OrderBy(set => set.Tokens.Id, StringComparer.Ordinal))
        {
            if (componentId is null)
            {
                knowledge.Document.StandaloneControlTokens.Add(tokens);
            }
            else if (knowledge.FindComponent(componentId) is { } component)
            {
                component.ControlTokens = tokens;
            }
        }

        knowledge.Document.GlobalTokens.AddRange(catalog.Global.OrderBy(token => token.Name, StringComparer.Ordinal));
    }
}
