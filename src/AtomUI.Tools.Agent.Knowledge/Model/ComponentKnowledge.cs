namespace AtomUI.Tools.Agent.Knowledge;

public class ComponentKnowledge
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Group { get; set; }
    public string Namespace { get; set; } = "";
    public string? Summary { get; set; }
    public LocalizedText? LocalizedSummary { get; set; }
    public List<string> BaseTypes { get; set; } = new List<string>();
    public List<string> NameConflicts { get; set; } = new List<string>();
    public string? ContentProperty { get; set; }
    public List<PropertyKnowledge> Properties { get; set; } = new List<PropertyKnowledge>();
    public List<EventKnowledge> Events { get; set; } = new List<EventKnowledge>();
    public List<MethodKnowledge> Methods { get; set; } = new List<MethodKnowledge>();
    public List<ItemDataKnowledge> ItemData { get; set; } = new List<ItemDataKnowledge>();
    public List<PseudoClassKnowledge> PseudoClasses { get; set; } = new List<PseudoClassKnowledge>();
    public List<SemanticPartKnowledge> SemanticParts { get; set; } = new List<SemanticPartKnowledge>();
    public List<TemplatePartKnowledge> TemplateParts { get; set; } = new List<TemplatePartKnowledge>();
    public AbstractTemplateKnowledge? AbstractTemplate { get; set; }
    public ControlTokensKnowledge? ControlTokens { get; set; }
    public ObsoleteKnowledge? Obsolete { get; set; }
    public string? Assembly { get; set; }
    public string? Since { get; set; }
    public ComponentNarrativeKnowledge? Narrative { get; set; }
    public string? NarrativeOf { get; set; }
    public List<ExtensionEntryKnowledge> Extensions { get; set; } = [];
}
