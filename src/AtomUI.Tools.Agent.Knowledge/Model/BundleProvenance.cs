namespace AtomUI.Tools.Agent.Knowledge;

public class BundleProvenance
{
    public int Standard { get; set; } = 1;
    public string ConformanceLevel { get; set; } = "";
    public string Product { get; set; } = "";
    public string Version { get; set; } = "";
    public string Repository { get; set; } = "";
    public string? SourceCommit { get; set; }
    public ExtractorKnowledge Extractor { get; set; } = new();
    public ExtractorKnowledge Tool { get; set; } = new();
    public int? ThemeContract { get; set; }
    public string? SinceBase { get; set; }
}
