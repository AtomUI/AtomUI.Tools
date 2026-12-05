namespace AtomUI.Tools.Agent.Knowledge;

public class BundleAssembly
{
    public string Name { get; set; } = "";
    public string? PackageId { get; set; }

    /// <summary>Source manifest version, available for validation before serialization.</summary>
    public string? Version { get; set; }

    public List<XmlnsKnowledge> Xmlns { get; set; } = [];
}
