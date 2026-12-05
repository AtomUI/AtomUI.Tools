namespace AtomUI.Tools.Agent.Knowledge;

public class MethodKnowledge
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Static { get; set; }
    public string Signature { get; set; } = "";
    public string DeclaredBy { get; set; } = "";
    public string? Summary { get; set; }
    public LocalizedText? LocalizedSummary { get; set; }
    public string? Since { get; set; }
}
