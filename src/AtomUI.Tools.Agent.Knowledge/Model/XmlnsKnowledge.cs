namespace AtomUI.Tools.Agent.Knowledge;

public class XmlnsKnowledge
{
    public string Uri { get; set; } = "";
    public string? Prefix { get; set; }
    public List<string> ClrNamespaces { get; set; } = new List<string>();
}
