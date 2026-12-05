namespace AtomUI.Tools.Agent.Knowledge;

public class BundleGuide
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "";
    public string? Version { get; set; }
    public string Source { get; set; } = "";
    public LocalizedText Content { get; set; } = new();
    public List<string> Examples { get; set; } = [];
    public List<string> References { get; set; } = [];
}
