namespace AtomUI.Tools.Agent.Knowledge;

public class SemanticPartKnowledge
{
    public string Name { get; set; } = "";
    public string? SelectorClass { get; set; }
    public string? StyleType { get; set; }
    public string? ContractType { get; set; }
    public string? Cardinality { get; set; }
    public string? Customization { get; set; }
    public bool CrossVisualRoot { get; set; }
    public bool RuntimeCreated { get; set; }
    public string? Since { get; set; }
    public LocalizedText? LocalizedSummary { get; set; }
}
