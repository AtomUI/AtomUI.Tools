using AtomUI.Tools.Agent.Docs.Tokens;
using AtomUI.Tools.Agent.Docs.Input.Merge;
using AtomUI.Tools.Agent.Docs.Publish;
using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Docs.Commands;

internal static class PublicationCommand
{
    public const string GenerateUsage = "  atomui-agent-docs generate <repository> <library> [--work-dir <path>] [--product <id>]... [--product-version <version>] [--source-commit <hash>] [--plan <file>] [--sparse] [--allow-dirty | --force [--reuse-prepared]] [--package-output <dir>]";
    public const string RerenderUsage = "  atomui-agent-docs generate --rerender <library> --product <id> --product-version <version>";
    public const string VerifyUsage = "  atomui-agent-docs verify <repository> <library> [generation selection options] | verify --rerender <library> --product <id> --product-version <version>";
    public const string RunUsage = "  atomui-agent-docs run <library> <repository>... [--product <id>]... [--allow-dirty]";

    private sealed record Source(MergeOptions Options, ProductPartition Partition, SourceIdentity Identity, string OriginalWork);

    public static async Task<int> RunAsync(string command, string[] arguments, TextWriter output, TextWriter diagnostics, CancellationToken ct = default)
    {
        var options = PublicationOptions.Parse(command, arguments);
        var snapshot = new PublicationSnapshot(options.Library, options.Sparse);
        var verify = command == "verify";
        if (options.Rerender)
        {
            var version = new LibraryVersion(options.Product!, options.Version!);
            var oldBundle = snapshot.Library.ReadBundle(version);
            var rendered = RenderedVersion.Build(oldBundle, snapshot.Read(version.Bundle));
            var rerender = snapshot.Prepare([rendered], verify ? PublishMode.Verify : PublishMode.Rerender);
            if (verify)
                snapshot.Verify(rerender);
            else
                PublishTransaction.Commit(snapshot, rerender, PublishMode.Rerender, options.PackageOutput);
            output.WriteLine(version.Directory);
            return 0;
        }

        var mode = verify ? PublishMode.Verify : options.Force ? PublishMode.Force : PublishMode.New;
        var work = new List<DirectoryInfo>();
        try
        {
            var sources = new List<Source>();
            foreach (var original in options.Sources)
            {
                var sourceRoot = PublicationPath.PhysicalDirectory(original.RepositoryRoot);
                var workRoot = PublicationPath.PhysicalDirectory(original.WorkDirectory);
                if (PublicationPath.Contains(snapshot.Root, sourceRoot) || PublicationPath.Contains(sourceRoot, snapshot.Root) ||
                    PublicationPath.Contains(snapshot.Root, workRoot) || PublicationPath.Contains(workRoot, snapshot.Root))
                    throw new InvalidDataException("Source, work artifacts and library must use separate publication targets.");
                var identity = await SourceIdentity.ReadAsync(original, options.AllowDirty, options.Force);
                var input = original with { SourceCommit = options.AllowDirty ? null : identity.Head };
                if (!verify && !options.ReusePrepared && (command == "run" || options.Force))
                {
                    var temporary = Directory.CreateTempSubdirectory("atomui-extract-run-");
                    work.Add(temporary);
                    var buildPath = TokenEvidence.BuildPath(original.WorkDirectory);
                    var configuration = File.Exists(buildPath) ? TokenEvidence.Read<TokenBuildReceipt>(buildPath).Assemblies
                        .Select(a => a.Configuration).Distinct(StringComparer.Ordinal).Single() : "Release";
                    await ExtractAsync(input.RepositoryRoot, temporary.FullName, configuration, diagnostics, ct);
                    input = input with { WorkDirectory = temporary.FullName };
                }

                // Read configuration first so a product filter can be shared across repositories.
                var repositoryConfig = Input.AgentConfigReader.Read(input.RepositoryRoot);
                sources.Add(new Source(input, new ProductPartition(repositoryConfig, [], new Dictionary<string, string>()), identity, original.WorkDirectory));
            }

            var selector = options.Sources[0].Products.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var catalogIds = sources.SelectMany(s => s.Partition.Config.Products.Select(p => p.Id)).ToArray();
            if (catalogIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != catalogIds.Length)
                throw new InvalidDataException("Multiple repositories claim the same product ID.");
            var unknown = selector.Except(catalogIds, StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToArray();
            if (unknown.Length > 0)
                throw new InvalidDataException($"Unknown products: {string.Join(", ", unknown)}.");

            var selectedSources = sources.Select(s =>
            {
                var selected = s.Partition.Config.Products.Where(p => selector.Count == 0 || selector.Contains(p.Id))
                    .Select(p => p.Id).ToArray();
                var partition = ProductPartition.Read(s.Options with { Products = selected }, skipSelection: selected.Length == 0);
                return s with { Partition = partition };
            }).ToArray();
            var byId = selectedSources.SelectMany(s => s.Partition.Selected.Select(p => (p.Config.Id, Source: s)))
                .ToDictionary(x => x.Id, x => x.Source, StringComparer.Ordinal);
            var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var source in selectedSources)
                foreach (var (package, owner) in source.Partition.PackageOwners)
                {
                    if (owners.TryGetValue(package, out var current) && current != owner)
                        throw new InvalidDataException($"Package '{package}' has conflicting owners '{current}' and '{owner}'.");
                    owners[package] = owner;
                }
            var union = new ProductPartition(selectedSources[0].Partition.Config,
                selectedSources.SelectMany(s => s.Partition.Selected).OrderBy(p => p.Config.Id, StringComparer.Ordinal).ToArray(), owners);
            var topology = MergeTopology.Create(union, snapshot.Library, diagnostics);
            if (!verify && options.Sources[0].PlanFile is { } planPath)
            {
                topology.Plan.Verify(planPath);
                using var plan = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(planPath));
                if (plan.RootElement.TryGetProperty("publishReadPaths", out var paths) &&
                    !paths.EnumerateArray().Select(x => x.GetString()).SequenceEqual(snapshot.RequiredPaths(byId.Keys)))
                    throw new InvalidDataException($"Publication paths differ from '{planPath}'. Run plan --publish again.");
            }

            if (options.Force)
            {
                foreach (var source in selectedSources)
                {
                    foreach (var product in source.Partition.Selected)
                        RequireOriginal(snapshot, product, source.Identity);
                    if (options.ReusePrepared && source.Partition.Selected.Count > 0)
                    {
                        var extraction = TokenEvidence.LoadExtraction(source.Options, source.Partition.Config, source.Identity);
                        foreach (var product in source.Partition.Selected)
                            TokenEvidence.Select(extraction, source.Options.WorkDirectory, product);
                    }
                }
            }

            if (!verify && !options.ReusePrepared && (command == "run" || options.Force))
            {
                foreach (var source in selectedSources)
                {
                    var buildPath = TokenEvidence.BuildPath(source.OriginalWork);
                    if (source.Partition.Selected.Count == 0 || !File.Exists(buildPath) &&
                        !source.Partition.Selected.Any(p => TokenEvidence.NeedsSnapshot(source.Options.WorkDirectory, p)))
                        continue;
                    await TokensCommand.CalculateAsync(source.Options, source.Partition, source.Identity,
                        new TokenSelection(null, null, buildPath), TextWriter.Null, diagnostics, ct);
                }
            }

            var completed = new Dictionary<string, BundleDocument>(StringComparer.Ordinal);
            var renderedVersions = new List<RenderedVersion>();
            foreach (var product in topology.Products)
            {
                var source = byId[product.Input.Config.Id];
                var verified = TokensCommand.ValidateForPublication(source.Options, source.Partition, product.Input, source.Identity);
                var bundle = BundleBuilder.Build(product, source.Partition.Config, source.Options with { VerifiedTokens = verified },
                    snapshot.Library, completed, diagnostics);
                completed.Add(product.Input.Config.Id, bundle);
                renderedVersions.Add(RenderedVersion.Build(bundle));
            }

            var candidate = snapshot.Prepare(renderedVersions, mode);
            foreach (var source in selectedSources)
            {
                var current = await SourceIdentity.ReadAsync(source.Options, options.AllowDirty, options.Force);
                if (current != source.Identity)
                    throw new InvalidDataException($"Source changed while preparing '{source.Options.RepositoryRoot}'.");
            }
            if (verify)
                snapshot.Verify(candidate);
            else
                PublishTransaction.Commit(snapshot, candidate, mode, options.PackageOutput);
            foreach (var version in candidate.Versions)
                output.WriteLine(version);
            return 0;
        }
        finally
        {
            foreach (var directory in work)
                directory.Delete(recursive: true);
        }
    }

    private static void RequireOriginal(PublicationSnapshot snapshot, ProductInput product, SourceIdentity identity)
    {
        var target = new LibraryVersion(product.Config.Id, product.Version);
        var original = snapshot.Library.ReadBundle(target).Provenance.SourceCommit;
        var manifest = snapshot.Version(target);
        snapshot.Read(target.Bundle);
        if (original is null || !string.Equals(original, manifest.SourceCommit, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(original, identity.Head, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Force rebuild of '{target.Directory}' requires the original verified source commit '{original ?? "(unrecorded)"}'.");
    }

    private static async Task ExtractAsync(string root, string work, string configuration, TextWriter diagnostics, CancellationToken ct)
    {
        var result = await TokenProcess.DotnetAsync(root,
            [typeof(Program).Assembly.Location, "extract", root, "--work-dir", work, "--configuration", configuration], ct);
        if (result.Error.Length > 0)
            diagnostics.Write(result.Error);
        if (result.Code != 0)
            throw new InvalidDataException($"Extraction for '{root}' failed ({result.Code}). {result.Output}");
    }
}
