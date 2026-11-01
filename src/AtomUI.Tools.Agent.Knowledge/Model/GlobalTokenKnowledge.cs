namespace AtomUI.Tools.Agent.Knowledge;

public class GlobalTokenKnowledge
{
    public string Name { get; set; } = "";
    public string Layer { get; set; } = "";
    public string Type { get; set; } = "";
    public string? Summary { get; set; }
    public string? Expression { get; set; }
    public List<TokenValueKnowledge> Values { get; set; } = new List<TokenValueKnowledge>();
}
