using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AtomUI.Tools.Agent.Docs.Commands;
using AtomUI.Tools.Agent.Docs.Input;
using AtomUI.Tools.Agent.Docs.Input.Merge;

namespace AtomUI.Tools.Agent.Docs.Tokens;

internal sealed record ExtractedAssembly(string Name, string Project, string Framework, string Configuration,
    string RuntimeIdentifier, string TargetPath, string AssetsPath, string Manifest, string ManifestSha256, bool SnapshotDeclared);
internal sealed record ExtractionReceipt(int SchemaVersion, string Repository, string? SourceCommit, string Sdk, ExtractedAssembly[] Assemblies);
internal sealed record BuildFile(string Path, string Sha256);
internal sealed record BuiltAssembly(string Name, string Project, string Framework, string Configuration, string RuntimeIdentifier,
    BuildFile Target, BuildFile Assets, BuildFile[] RuntimeFiles, BuildFile[] ProjectOutputs);
internal sealed record TokenBuildReceipt(int SchemaVersion, string Repository, string SourceCommit, string Sdk, BuiltAssembly[] Assemblies, string? BuildInvocationSha256 = null);
internal sealed record SnapshotReceipt(int SchemaVersion, string Product, string Version, string SourceCommit,
    string ExtractionSha256, string BuildSha256, string? Provider, string? SnapshotSha256);
internal sealed record VerifiedSnapshot(string? Content);

internal static class TokenEvidence
{
    public const string ExtractionFile = "extract-receipt.json";
    public const string BuildFileName = "token-build.json";
    public const string SnapshotFile = "token-values.json";
    public const string SnapshotReceiptFile = "receipt.json";
    public static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static string Json<T>(T value) => JsonSerializer.Serialize(value, Format) + "\n";
    public static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    public static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    public static string BuildDimension(string value)
    {
        if (value.Length == 0 || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '_' or '-')))
            throw new ArgumentException($"Invalid build dimension '{value}'.");
        return value;
    }

    public static string ExtractionPath(string work) => Path.Combine(work, "knowledge", ExtractionFile);
    public static string BuildPath(string work) => Path.Combine(work, BuildFileName);
    public static string SnapshotPath(string work, string product) => Path.Combine(work, "tokens", product, SnapshotFile);
    public static string ReceiptPath(string work, string product) => Path.Combine(work, "tokens", product, SnapshotReceiptFile);

    public static T Read<T>(string path)
    {
        if (!File.Exists(path))
            throw new InvalidDataException($"Required Token evidence is missing at '{path}'.");
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), Format)
                ?? throw new InvalidDataException($"Empty Token evidence at '{path}'.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Invalid Token evidence at '{path}': {exception.Message}", exception);
        }
    }

    public static ExtractionReceipt LoadExtraction(MergeOptions options, AgentConfig config, SourceIdentity identity)
    {
        var receipt = Read<ExtractionReceipt>(ExtractionPath(options.WorkDirectory));
        if (receipt.SchemaVersion != 1 || receipt.Repository != config.Repository ||
            identity.Dirty || identity.Head is null || receipt.SourceCommit != identity.Head)
            throw new InvalidDataException($"Token extraction source commit mismatch for '{config.Repository}'. Run extract at the current clean HEAD.");
        return receipt;
    }

    public static ExtractedAssembly[] Select(ExtractionReceipt receipt, string work, ProductInput product)
    {
        var selected = product.Config.Assemblies.Select(name =>
        {
            var assembly = receipt.Assemblies.SingleOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException($"Product '{product.Config.Id}' has no extraction evidence for '{name}'.");
            if (assembly.Manifest != assembly.Name + ".knowledge.json" || Path.GetFileName(assembly.Manifest) != assembly.Manifest)
                throw new InvalidDataException($"Unexpected manifest path in extraction evidence for '{name}'.");
            RequireHash(Path.Combine(work, "knowledge", assembly.Manifest), assembly.ManifestSha256);
            return assembly;
        }).OrderBy(a => a.Name, StringComparer.Ordinal).ToArray();
        return selected;
    }

    public static string ExtractionFingerprint(ExtractionReceipt receipt, ExtractedAssembly[] assemblies) =>
        Hash(Utf8.GetBytes(Json(receipt with { Assemblies = assemblies })));

    public static bool NeedsSnapshot(string work, ProductInput product)
    {
        if (product.Manifests.Any(m => m.GlobalTokens.Count > 0 || m.StandaloneControlTokens.Count > 0 ||
            m.Components.Any(c => c.ControlTokens is not null)))
            return true;
        var path = ExtractionPath(work);
        return File.Exists(path) && Read<ExtractionReceipt>(path).Assemblies.Any(a =>
            a.SnapshotDeclared && product.Config.Assemblies.Contains(a.Name, StringComparer.OrdinalIgnoreCase));
    }

    public static void RequireHash(string path, string expected)
    {
        if (!File.Exists(path) || HashFile(path) != expected)
            throw new InvalidDataException($"Token evidence hash mismatch for '{path}'. Recreate the evidence against the actual input.");
    }
}
