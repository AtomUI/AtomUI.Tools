namespace AtomUI.Tools.Agent.Knowledge;

public class EventKnowledge
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public string ArgsType { get; set; } = "";
    public bool Cancelable { get; set; }
    public string DeclaredBy { get; set; } = "";
    public string? Summary { get; set; }
    public LocalizedText? LocalizedSummary { get; set; }
    public string? Since { get; set; }
}
