namespace AtomUI.Tools.Agent.Knowledge;

public class BundleDocument
{
    public int SchemaVersion { get; set; } = 1;
    public BundleProvenance Provenance { get; set; } = new();
    public BundleProduct Product { get; set; } = new();
    public List<BundleAssembly> Assemblies { get; set; } = [];
    public List<BundleDependency> Dependencies { get; set; } = [];
    public List<ComponentKnowledge> Components { get; set; } = [];
    public List<DataTypeKnowledge> DataTypes { get; set; } = [];
    public List<EnumKnowledge> Enums { get; set; } = [];
    public List<GlobalTokenKnowledge> GlobalTokens { get; set; } = [];
    public List<ControlTokensKnowledge> StandaloneControlTokens { get; set; } = [];
    public List<TokenVariantKnowledge> TokenVariants { get; set; } = [];
    public List<ExternalTokenValuesKnowledge> ExternalTokenValues { get; set; } = [];
    public List<ExternalTypeKnowledge> ExternalTypes { get; set; } = [];
    public List<BundleGuide> Guides { get; set; } = [];
    public List<BundleRule> Rules { get; set; } = [];
    public List<BundleExample> Examples { get; set; } = [];
    public List<ExtensionDescriptorKnowledge> ExtensionDescriptors { get; set; } = [];
    public List<ExtensionEntryKnowledge> Extensions { get; set; } = [];
}
