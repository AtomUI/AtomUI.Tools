namespace AtomUI.Tools.Agent.Knowledge;

public class TokenKnowledge
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string? Summary { get; set; }
    public LocalizedText? LocalizedSummary { get; set; }
    public List<TokenVariantValueKnowledge> Values { get; set; } = [];
    public string? Since { get; set; }
}
