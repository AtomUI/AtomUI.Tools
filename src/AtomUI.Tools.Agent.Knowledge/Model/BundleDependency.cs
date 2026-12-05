namespace AtomUI.Tools.Agent.Knowledge;

public class BundleDependency
{
    public string PackageId { get; set; } = "";
    public string Version { get; set; } = "";
    public string? Product { get; set; }
    public string? ProductVersion { get; set; }
}
