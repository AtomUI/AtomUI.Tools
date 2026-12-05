namespace AtomUI.Tools.Agent.Knowledge;

public class ControlTokensKnowledge
{
    public string Id { get; set; } = "";
    public string? Assembly { get; set; }
    public string? Identity { get; set; }
    public string? KindType { get; set; }
    public List<TokenKnowledge> Tokens { get; set; } = new List<TokenKnowledge>();
}
