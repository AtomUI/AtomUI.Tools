namespace AtomUI.Tools.Agent.Knowledge;

public class EnumKnowledge
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Namespace { get; set; } = "";
    public bool Flags { get; set; }
    public string? Summary { get; set; }
    public LocalizedText? LocalizedSummary { get; set; }
    public List<EnumMemberKnowledge> Members { get; set; } = new List<EnumMemberKnowledge>();
    public string? Assembly { get; set; }
    public string? Since { get; set; }
}
