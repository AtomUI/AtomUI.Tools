namespace AtomUI.Tools.Agent.Knowledge;

public class PropertyKnowledge
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Type { get; set; } = "";
    public string DeclaredBy { get; set; } = "";
    public string Access { get; set; } = "";
    public string? BindingMode { get; set; }
    public bool Inherits { get; set; }
    public List<DefaultValueKnowledge> Defaults { get; set; } = new List<DefaultValueKnowledge>();
    public string? AttachedTargetType { get; set; }
    public string? TemplateOf { get; set; }
    public List<string> DependsOn { get; set; } = new List<string>();
    public string? Summary { get; set; }
    public LocalizedText? LocalizedSummary { get; set; }
    public string? Since { get; set; }
    public ObsoleteKnowledge? Obsolete { get; set; }
}
