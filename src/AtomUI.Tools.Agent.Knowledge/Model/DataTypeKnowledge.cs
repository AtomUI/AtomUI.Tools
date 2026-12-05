namespace AtomUI.Tools.Agent.Knowledge;

public class DataTypeKnowledge
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Namespace { get; set; } = "";
    public string? Summary { get; set; }
    public LocalizedText? LocalizedSummary { get; set; }
    public List<PropertyKnowledge> Properties { get; set; } = new List<PropertyKnowledge>();
    public List<string> Implements { get; set; } = new List<string>();
    public string? Assembly { get; set; }
    public string? Since { get; set; }
}
