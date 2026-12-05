using Microsoft.CodeAnalysis;
using System.Text.Json;

namespace AtomUI.Tools.Agent.Docs.Input;

internal sealed record AgentConfig(int Standard, string Repository, string[] Projects, string? TargetFramework,
    HashSet<string> IgnoredAssemblies, Dictionary<string, DiagnosticSeverity> RuleSeverity,
    string[] ExtractionPlugins, ProductConfig[] Products);

internal sealed record ProductConfig(string Id, string[] Aliases, string DisplayName, JsonElement Description, string Level,
    string Visibility, string[] Languages, string DefaultLanguage, string[] Assemblies, string? CarrierPackage,
    string NarrativeRoot, string? Samples, string[]? ThemeFiles, JsonElement Groups, JsonElement RelatedDocs);
