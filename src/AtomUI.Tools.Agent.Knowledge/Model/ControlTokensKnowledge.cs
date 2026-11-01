namespace AtomUI.Tools.Agent.Knowledge;

public class ControlTokensKnowledge
{
    public string Identity { get; set; } = "";
    public string KindType { get; set; } = "";
    public List<TokenKnowledge> Tokens { get; set; } = new List<TokenKnowledge>();
}
