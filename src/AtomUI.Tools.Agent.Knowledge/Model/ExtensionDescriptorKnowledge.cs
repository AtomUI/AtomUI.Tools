namespace AtomUI.Tools.Agent.Knowledge;

public class ExtensionDescriptorKnowledge
{
    public string Namespace { get; set; } = "";
    public string Scope { get; set; } = "";
    public LocalizedText Titles { get; set; } = new();
    public List<ExtensionFieldDescriptorKnowledge> Fields { get; set; } = [];
}
