namespace AtomUI.Tools.LLMsGenerator.Config;

public sealed class LLMsGeneratorConfig
{
    public int SchemaVersion { get; set; }

    public string ProjectId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string DefaultLanguage { get; set; } = string.Empty;

    public List<string> Languages { get; set; } = [];

    public LLMsVisibilityConfig Visibility { get; set; } = new();

    public List<LLMsControlSetConfig> ControlSets { get; set; } = [];

    public string DefaultPackage { get; set; } = string.Empty;

    public string DefaultNamespace { get; set; } = string.Empty;

    public string DefaultAxamlNamespace { get; set; } = string.Empty;

    public List<string[]> RelatedDocs { get; set; } = [];

    public List<string[]> ForbiddenPatterns { get; set; } = [];
}

public sealed class LLMsVisibilityConfig
{
    public string Default { get; set; } = "public";

    public List<string> Included { get; set; } = [];

    public List<string> Excluded { get; set; } = [];
}

public sealed class LLMsControlSetConfig
{
    public string Id { get; set; } = string.Empty;

    public string Platform { get; set; } = string.Empty;

    public string DocsRoot { get; set; } = string.Empty;

    public string GalleryRoot { get; set; } = string.Empty;

    public List<string> SourceRoots { get; set; } = [];

    public List<string> CategoryOrder { get; set; } = [];
}
