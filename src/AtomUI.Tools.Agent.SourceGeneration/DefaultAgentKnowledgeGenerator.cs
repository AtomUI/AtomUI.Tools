using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration;

/// <summary>The generator used when <c>AtomUIAgentKnowledgeGenerator</c> is empty or <c>default</c>.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class DefaultAgentKnowledgeGenerator : AgentKnowledgeGenerator
{
    protected override string GeneratorId => KnowledgeOptions.DefaultGeneratorId;
}
