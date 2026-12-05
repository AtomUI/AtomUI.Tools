namespace AtomUI.Tools.Agent.Knowledge;

public class AbstractTemplateKnowledge
{
    public string Theme { get; set; } = "";
    public TemplateNodeKnowledge Root { get; set; } = new();
}
