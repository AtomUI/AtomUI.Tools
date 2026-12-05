using AtomUI.Tools.Agent.Docs.Input;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Docs.Tokens;

internal sealed record TokenProvider(BuildFile Assembly, string Identity, string Type, string Method)
{
    public string Display => $"{Identity} {Type}::{Method}";
}

internal static class ProviderLocator
{
    public static TokenProvider? Find(string product, TokenRuntime runtime, AgentConfig config, TextWriter diagnostics)
    {
        var candidates = new List<(TokenProvider Provider, bool Local)>();
        var failure = false;
        foreach (var assembly in runtime.Assemblies)
        {
            var metadata = assembly.Metadata;
            if (!metadata.Theme.Any(x => x.Key == TokenMetadata.ProviderKey))
                continue;
            var declaration = metadata.Theme.Where(x => x.Key == TokenMetadata.ProviderKey).ToArray();
            var versions = metadata.Theme.Where(x => x.Key == TokenMetadata.VersionKey).ToArray();
            if (declaration.Length != 1 || versions.Length != 1 || versions[0].Value != "1")
            {
                Report("ATOMUIAGENT013", assembly, "missing, repeated or unsupported Token snapshot mapping / contract version");
                continue;
            }
            var name = declaration[0].Value.Split("::", StringSplitOptions.None);
            if (name.Length != 2 || name.Any(string.IsNullOrWhiteSpace))
            {
                Report("ATOMUIAGENT013", assembly, $"invalid snapshot entry '{declaration[0].Value}'");
                continue;
            }
            var method = TokenMetadata.FindMethod(assembly.File.Path, name[0], name[1]);
            if (!method.Valid)
            {
                Report(method.Found ? "ATOMUIAGENT014" : "ATOMUIAGENT013", assembly,
                    $"snapshot entry '{declaration[0].Value}' {(method.Found ? "has an invalid signature" : "was not found in its declaring assembly")}");
                continue;
            }
            candidates.Add((new TokenProvider(assembly.File, metadata.Name.FullName, name[0], name[1]), assembly.ProductOutput));
        }
        if (failure)
            throw new InvalidDataException($"Token snapshot mappings failed validation for '{product}'.");
        var local = candidates.Where(c => c.Local).Select(c => c.Provider).ToArray();
        var usable = local.Length == 0 ? candidates.Select(c => c.Provider).ToArray() : local;
        if (usable.Length > 1)
        {
            var precedence = local.Length == 0 ? "dependency" : "product";
            throw new InvalidDataException($"Ambiguous {precedence} Token snapshot providers for '{product}': {string.Join(", ", usable.Select(p => p.Display))}.");
        }
        return usable.SingleOrDefault();

        void Report(string id, RuntimeAssembly assembly, string message)
        {
            var error = config.RuleSeverity.GetValueOrDefault(id, DiagnosticSeverity.Warning) == DiagnosticSeverity.Error;
            failure |= error;
            diagnostics.WriteLine($"'{assembly.File.Path}': {(error ? "error" : "warning")} {id}: {product}: {assembly.Metadata.Name.FullName}: {message}.");
        }
    }
}
