using AtomUI.Tools.LLMsGenerator.Versioning;

namespace AtomUI.Tools.LLMsGenerator.Writers;

public sealed record LLMsBuildInfo(ProductVersion Version, string? SourceCommit, string GeneratorVersion);
