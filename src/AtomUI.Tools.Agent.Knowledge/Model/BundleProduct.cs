namespace AtomUI.Tools.Agent.Knowledge;

public class BundleProduct
{
    public string Id { get; set; } = "";
    public List<string> Aliases { get; set; } = [];
    public string DisplayName { get; set; } = "";
    public LocalizedText Description { get; set; } = new();
    public string DefaultLanguage { get; set; } = "";
    public List<string> Languages { get; set; } = [];
    public string Visibility { get; set; } = "";
    public string? CarrierPackage { get; set; }
    public List<BundleGroup> Groups { get; set; } = [];
    public List<BundleLink> RelatedDocs { get; set; } = [];
}

public class BundleGroup
{
    public string Id { get; set; } = "";
    public LocalizedText Titles { get; set; } = new();
}

public class BundleLink
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
}
