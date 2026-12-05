using AtomUI.Tools.Agent.Extraction.Contributors;

namespace AtomUI.Tools.Agent.Extraction;

/// <summary>
/// Built-in generic contributors in their fixed execution order. Later tasks append the member and theme
/// contributors here; product contributors always run after this list.
/// </summary>
internal static class BuiltInContributors
{
    public static IReadOnlyList<IKnowledgeContributor> Create()
        => new IKnowledgeContributor[]
        {
            new AssemblyContributor(),
            new ComponentContributor(),
            new PropertyContributor(),
            new EventContributor(),
            new MethodContributor(),
            new DataTypeContributor(),
            new ItemDataContributor(),
            new PseudoClassContributor(),
            new TemplatePartContributor(),
            new EnumContributor(),
            new SemanticPartContributor(),
            new TokenContributor(),
            new ThemeDefaultsContributor(),
            new AbstractTemplateContributor(),
        };
}
