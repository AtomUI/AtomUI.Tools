namespace AtomUI.Tools.Agent.Knowledge;

public class KnowledgeDocument
{
    public int SchemaVersion { get; set; } = 1;
    public int Standard { get; set; } = 1;
    public AssemblyKnowledge Assembly { get; set; } = new AssemblyKnowledge();
    public ExtractorKnowledge Extractor { get; set; } = new ExtractorKnowledge();
    public List<DependencyKnowledge> Dependencies { get; set; } = new List<DependencyKnowledge>();
    public List<XmlnsKnowledge> Xmlns { get; set; } = new List<XmlnsKnowledge>();
    public List<ComponentKnowledge> Components { get; set; } = new List<ComponentKnowledge>();
    public List<DataTypeKnowledge> DataTypes { get; set; } = new List<DataTypeKnowledge>();
    public List<EnumKnowledge> Enums { get; set; } = new List<EnumKnowledge>();
    public List<GlobalTokenKnowledge> GlobalTokens { get; set; } = new List<GlobalTokenKnowledge>();
    public List<ControlTokensKnowledge> StandaloneControlTokens { get; set; } = [];
    public List<ExtensionDescriptorKnowledge> ExtensionDescriptors { get; set; } = [];
    public List<ExtensionEntryKnowledge> Extensions { get; set; } = [];
}
