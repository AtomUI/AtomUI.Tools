namespace AtomUI.Tools.Agent.Knowledge;

public class EnumMemberKnowledge
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public long Value { get; set; }
    public string? Summary { get; set; }
    public LocalizedText? LocalizedSummary { get; set; }
    public string? Since { get; set; }
}
