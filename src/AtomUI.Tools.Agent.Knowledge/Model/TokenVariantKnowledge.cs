namespace AtomUI.Tools.Agent.Knowledge;

public class TokenVariantKnowledge
{
    public string Id { get; set; } = "";
    public List<KeyValuePair<string, string>> Dimensions { get; set; } = [];
    public bool Featured { get; set; }
}
