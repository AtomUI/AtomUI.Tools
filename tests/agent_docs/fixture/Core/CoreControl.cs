using System.Reflection;
using AtomUI.Tools.Agent;
using Avalonia.Controls;

[assembly: LLMsExport(typeof(Fixture.CoreControl), LLMsCategory.General)]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.ContractVersion", "1")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.ControlTokenAttribute", "Fixture.ControlTokensAttribute")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.GlobalTokenAttribute", "Fixture.GlobalTokensAttribute")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.TokenLayerAttribute", "Fixture.TokenLayerAttribute")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.TokenRootType", "Fixture.TokenRoot")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.TokenSnapshotProvider", "Fixture.CoreSnapshot::Export")]

namespace Fixture;

[AttributeUsage(AttributeTargets.Class)]
public sealed class ControlTokensAttribute : Attribute;

[AttributeUsage(AttributeTargets.Class)]
public sealed class GlobalTokensAttribute : Attribute;

public enum Layer { Seed, Map, Alias }

[AttributeUsage(AttributeTargets.Property)]
public sealed class TokenLayerAttribute(Layer layer) : Attribute
{
    public Layer Kind { get; } = layer;
}

public class TokenRoot;

/// <summary>Core control for the fixture.</summary>
public class CoreControl : Control;

[ControlTokens]
public class CoreControlToken : TokenRoot
{
    /// <summary>Example spacing.</summary>
    public int Spacing { get; set; }
}

[GlobalTokens]
public class CoreValues : TokenRoot
{
    [TokenLayer(Layer.Seed)] public int Primary { get; set; }
}

public static class CoreSnapshot
{
    public static string Export(IReadOnlyList<Assembly> assemblies) => """
        {"contractVersion":1,"variants":[{"id":"light","dimensions":{"mode":"Light"},"featured":true}],
          "globalTokens":{"Primary":{"light":"4"}},"controlTokens":{"T:Fixture.CoreControlToken":{"Spacing":{"light":"9"}}}}
        """;
}
