namespace AtomUI.Tools.Agent.Knowledge;

public class ExternalTokenValuesKnowledge
{
    public string TokenSet { get; set; } = "";
    public string Product { get; set; } = "";
    public string ProductVersion { get; set; } = "";
    public string? Url { get; set; }
    public List<TokenValueSetKnowledge> Values { get; set; } = [];
}
