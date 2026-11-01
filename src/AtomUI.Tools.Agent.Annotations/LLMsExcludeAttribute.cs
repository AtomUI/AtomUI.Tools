using System.Diagnostics;

namespace AtomUI.Tools.Agent;

/// <summary>Excludes a type, or one logical member of a type, from the knowledge manifest.</summary>
[Conditional("ATOMUI_AGENT_KNOWLEDGE")]
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class LLMsExcludeAttribute : Attribute
{
    public LLMsExcludeAttribute(Type type)
    {
        Type = type;
    }

    public LLMsExcludeAttribute(Type type, string member)
    {
        Type = type;
        Member = member;
    }

    public Type Type { get; }

    public string? Member { get; }
}
