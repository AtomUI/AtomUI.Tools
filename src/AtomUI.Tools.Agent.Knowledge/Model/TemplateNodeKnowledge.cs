namespace AtomUI.Tools.Agent.Knowledge;

public class TemplateNodeKnowledge
{
    public string Type { get; set; } = "";
    public string? Name { get; set; }
    public string? Stability { get; set; }
    public bool Truncated { get; set; }
    public List<TemplateNodeKnowledge> Children { get; set; } = [];
}
