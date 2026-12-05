namespace AtomUI.Tools.Agent.Knowledge;

public class BundleExample
{
    public string Id { get; set; } = "";
    public LocalizedText Titles { get; set; } = new();
    public List<BundleExampleFile> Files { get; set; } = [];
}

public class BundleExampleFile
{
    public string Path { get; set; } = "";
    public string Language { get; set; } = "";
    public string Content { get; set; } = "";
}
