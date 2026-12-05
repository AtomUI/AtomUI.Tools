namespace AtomUI.Tools.Agent.Knowledge;

public class BundleRule
{
    public string Id { get; set; } = "";
    public string Level { get; set; } = "";
    public LocalizedText Statement { get; set; } = new();
    public string? BadExample { get; set; }
    public string? GoodExample { get; set; }
    public List<string> References { get; set; } = [];
}
