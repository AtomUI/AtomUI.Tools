namespace AtomUI.Tools.Agent.Knowledge;

public class ComponentNarrativeKnowledge
{
    public string Source { get; set; } = "";
    public LocalizedText? Usage { get; set; }
    public LocalizedText? NotUsage { get; set; }
    public LocalizedText? Composition { get; set; }
    public LocalizedText? Pitfalls { get; set; }
    public List<AlternativeKnowledge> Alternatives { get; set; } = [];
    public List<string> Examples { get; set; } = [];
    public List<string> Rules { get; set; } = [];
    public List<string> References { get; set; } = [];
}
