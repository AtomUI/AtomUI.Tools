using System.Reflection;
using AtomUI.Tools.Agent;

[assembly: LLMsExport(typeof(Fixture.DesignControl), LLMsCategory.General)]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.ContractVersion", "1")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.TokenSnapshotProvider", "Fixture.DesignSnapshot::Export")]

namespace Fixture;

/// <summary>Design control for the fixture.</summary>
public class DesignControl : CoreControl;

[GlobalTokens]
public class DesignValues : TokenRoot
{
    [TokenLayer(Layer.Seed)] public int Primary { get; set; }
}

public static class DesignSnapshot
{
    public static string Export(IReadOnlyList<Assembly> assemblies) => """
        {"contractVersion":1,"variants":[{"id":"light","dimensions":{"mode":"Light"},"featured":true}],
          "globalTokens":{"Primary":{"light":"7"}},"controlTokens":{"T:Fixture.CoreControlToken":{"Spacing":{"light":"11"}}}}
        """;
}
