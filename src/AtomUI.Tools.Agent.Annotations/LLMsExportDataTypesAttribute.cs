using System.Diagnostics;

namespace AtomUI.Tools.Agent;

/// <summary>Exports data types (enums, POCOs, interfaces) of this assembly.</summary>
[Conditional("ATOMUI_AGENT_KNOWLEDGE")]
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class LLMsExportDataTypesAttribute : Attribute
{
    public LLMsExportDataTypesAttribute(params Type[] types)
    {
        Types = types;
    }

    public Type[] Types { get; }
}
