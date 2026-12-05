using System.Text.Json;
using AtomUI.Tools.Agent.Docs.Input.Merge;
using AtomUI.Tools.Agent.Docs.Tokens;
using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Docs.Commands;

internal static class TokensCommand
{
    public const string Usage = """
          atomui-agent-docs tokens <repository> [--work-dir <path>] [--product <id>]... [--target-framework <tfm>] [--configuration <name>] [--source-commit <sha>] [--build-receipt <path>]
          atomui-agent-docs tokens capture <repository> [same selection options] [-- dotnet build ...]
        """;

    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter diagnostics, CancellationToken ct = default)
    {
        if (args is ["--help" or "-h"] or ["capture", "--help" or "-h"])
        {
            output.WriteLine(Usage);
            return 0;
        }
        var capture = args.FirstOrDefault() == "capture";
        var (options, selection) = TokenSelection.Parse(capture ? args[1..] : args, capture);
        if (capture)
        {
            output.WriteLine(await TokenBuildCapture.CaptureAsync(options, selection, ct));
            return 0;
        }

        var partition = ProductPartition.Read(options);
        var identity = await SourceIdentity.ReadAsync(options, allowDirty: false, requireCleanCommit: true);
        await CalculateAsync(options, partition, identity, selection, output, diagnostics, ct);
        return 0;
    }

    internal static async Task CalculateAsync(MergeOptions options, ProductPartition partition, SourceIdentity source,
        TokenSelection selection, TextWriter output, TextWriter diagnostics, CancellationToken ct = default)
    {
        var extraction = TokenEvidence.LoadExtraction(options, partition.Config, source);
        var products = partition.Selected.Select(p => (Input: p, Assemblies: TokenEvidence.Select(extraction, options.WorkDirectory, p))).ToArray();
        selection.Verify(products.SelectMany(p => p.Assemblies));
        var receiptPath = selection.BuildReceipt ?? TokenEvidence.BuildPath(options.WorkDirectory);
        var build = File.Exists(receiptPath) || products.Any(p => TokenEvidence.NeedsSnapshot(options.WorkDirectory, p.Input))
            ? TokenEvidence.Read<TokenBuildReceipt>(receiptPath) : null;
        var buildHash = build is null ? "" : TokenEvidence.Hash(TokenEvidence.Utf8.GetBytes(TokenEvidence.Json(build)));
        var results = new List<SnapshotResult>();
        foreach (var product in products)
        {
            ct.ThrowIfCancellationRequested();
            var id = product.Input.Config.Id;
            TokenProvider? provider = null;
            string? content = null;
            if (build is not null)
            {
                var assembly = TokenBuildCapture.Verify(build, extraction, product.Assemblies);
                var runtime = TokenRuntime.Resolve(assembly);
                provider = ProviderLocator.Find(id, runtime, partition.Config, diagnostics);
                if (provider is not null)
                {
                    var raw = await TokenWorker.RunAsync(options.RepositoryRoot, id, provider, runtime, diagnostics, ct);
                    content = TokenValuesJson.Write(Parse(raw, product.Input));
                }
            }
            if (provider is null && HasDeclaredTokens(product.Input))
                throw new InvalidDataException($"Product '{id}' declares Tokens but has no valid snapshot provider.");
            results.Add(new SnapshotResult(id, content, new SnapshotReceipt(1, id, product.Input.Version.ToString(), extraction.SourceCommit!,
                TokenEvidence.ExtractionFingerprint(extraction, product.Assemblies), buildHash, provider?.Display,
                content is null ? null : TokenEvidence.Hash(TokenEvidence.Utf8.GetBytes(content)))));
        }
        if (source != await SourceIdentity.ReadAsync(options, allowDirty: false, requireCleanCommit: true))
            throw new InvalidDataException("Source commit moved during Token snapshot calculation.");
        var current = TokenEvidence.LoadExtraction(options, partition.Config, source);
        foreach (var product in products)
        {
            var latest = TokenEvidence.Select(current, options.WorkDirectory, product.Input);
            if (TokenEvidence.ExtractionFingerprint(current, latest) != TokenEvidence.ExtractionFingerprint(extraction, product.Assemblies))
                throw new InvalidDataException($"Extraction changed during Token calculation for '{product.Input.Config.Id}'.");
            if (build is not null)
                TokenBuildCapture.Verify(build, current, latest);
        }
        if (build is not null && TokenEvidence.Hash(TokenEvidence.Utf8.GetBytes(TokenEvidence.Json(TokenEvidence.Read<TokenBuildReceipt>(receiptPath)))) != buildHash)
            throw new InvalidDataException("Build receipt changed during Token snapshot calculation.");

        TokenSnapshotOutput.Commit(options.WorkDirectory, results);
        foreach (var result in results)
            output.WriteLine(result.Content is null ? $"{result.Product}: skipped (no applicable Token snapshot provider)" :
                $"{result.Product}: {TokenEvidence.SnapshotPath(options.WorkDirectory, result.Product)}");
    }

    public static VerifiedSnapshot ValidateForPublication(MergeOptions options, ProductPartition partition, ProductInput product,
        SourceIdentity source)
    {
        var id = product.Config.Id;
        var path = TokenEvidence.SnapshotPath(options.WorkDirectory, id);
        var stamp = TokenEvidence.ReceiptPath(options.WorkDirectory, id);
        var legacy = partition.Config.Products.Length == 1 && File.Exists(Path.Combine(options.WorkDirectory, TokenEvidence.SnapshotFile));
        if (!File.Exists(stamp) && !File.Exists(path) && !legacy && !TokenEvidence.NeedsSnapshot(options.WorkDirectory, product))
            return new VerifiedSnapshot(null);
        var extraction = TokenEvidence.LoadExtraction(options, partition.Config, source);
        var inputs = TokenEvidence.Select(extraction, options.WorkDirectory, product);
        var receipt = TokenEvidence.Read<SnapshotReceipt>(stamp);
        if (receipt.SchemaVersion != 1 || receipt.Product != id || receipt.Version != product.Version.ToString() ||
            receipt.SourceCommit != extraction.SourceCommit || receipt.ExtractionSha256 != TokenEvidence.ExtractionFingerprint(extraction, inputs))
            throw new InvalidDataException($"Token snapshot identity mismatch for '{id}'. Run tokens with the current extraction and build evidence.");
        if (receipt.Provider is null)
        {
            if (receipt.SnapshotSha256 is not null || File.Exists(path) || HasDeclaredTokens(product))
                throw new InvalidDataException($"Token snapshot skip evidence does not match the current files or declarations for '{id}'.");
            return new VerifiedSnapshot(null);
        }
        if (!File.Exists(path) || receipt.SnapshotSha256 is null || receipt.BuildSha256.Length != 64)
            throw new InvalidDataException($"Token snapshot or build evidence is missing for '{id}'.");
        var bytes = File.ReadAllBytes(path);
        if (TokenEvidence.Hash(bytes) != receipt.SnapshotSha256)
            throw new InvalidDataException($"Token snapshot hash mismatch for '{id}' at '{path}'. Run tokens again.");
        return new VerifiedSnapshot(TokenEvidence.Utf8.GetString(bytes));
    }

    private static bool HasDeclaredTokens(ProductInput product) => product.Manifests.Any(m =>
        m.GlobalTokens.Count > 0 || m.StandaloneControlTokens.Count > 0 || m.Components.Any(c => c.ControlTokens is not null));

    private static TokenValuesDocument Parse(string json, ProductInput product)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            CheckObjectKeys(document.RootElement);
            var values = TokenValuesJson.Read(json);
            var errors = TokenValuesValidator.Validate(values);
            if (errors.Count > 0)
                throw new InvalidDataException(string.Join(Environment.NewLine, errors));
            var globals = product.Manifests.SelectMany(m => m.GlobalTokens).Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
            var sets = product.Manifests.SelectMany(m => m.StandaloneControlTokens.Concat(
                m.Components.Select(c => c.ControlTokens).OfType<ControlTokensKnowledge>()))
                .ToDictionary(s => s.Id, s => s.Tokens.Select(t => t.Name).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
            foreach (var token in values.GlobalTokens.Where(t => !globals.Contains(t.Token)))
                throw new InvalidDataException($"Undeclared global Token '{token.Token}'.");
            foreach (var set in values.ControlTokens)
            {
                if (sets.TryGetValue(set.TokenSet, out var members) && set.Tokens.FirstOrDefault(t => !members.Contains(t.Token)) is { } invalid)
                    throw new InvalidDataException($"Undeclared Token '{invalid.Token}' in '{set.TokenSet}'.");
            }
            return values;
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException or FormatException or InvalidOperationException)
        {
            throw new InvalidDataException($"Invalid Token snapshot for '{product.Config.Id}': {exception.Message}", exception);
        }
    }

    private static void CheckObjectKeys(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
                CheckObjectKeys(item);
        }
        if (value.ValueKind != JsonValueKind.Object)
            return;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
        {
            if (!keys.Add(property.Name))
                throw new InvalidDataException($"Duplicate JSON key '{property.Name}'.");
            CheckObjectKeys(property.Value);
        }
    }
}
