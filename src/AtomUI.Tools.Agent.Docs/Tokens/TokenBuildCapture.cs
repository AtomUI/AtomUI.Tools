using System.Reflection;
using System.Runtime.InteropServices;
using AtomUI.Tools.Agent.Docs.Publish;
using System.Text.Json;
using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.Docs.Commands;
using AtomUI.Tools.Agent.Docs.Extract;
using AtomUI.Tools.Agent.Docs.Input.Merge;
using Microsoft.Build.Framework;

namespace AtomUI.Tools.Agent.Docs.Tokens;

internal static partial class TokenBuildCapture
{
    public static async Task<string> CaptureAsync(MergeOptions options, TokenSelection selection, CancellationToken cancellationToken)
    {
        var partition = ProductPartition.Read(options);
        var source = await SourceIdentity.ReadAsync(options, allowDirty: false, requireCleanCommit: true);
        var extraction = TokenEvidence.LoadExtraction(options, partition.Config, source);
        var inputs = partition.Selected.SelectMany(product => TokenEvidence.Select(extraction, options.WorkDirectory, product))
            .DistinctBy(s => s.Name, StringComparer.OrdinalIgnoreCase).OrderBy(s => s.Project, StringComparer.Ordinal).ToArray();
        selection.Verify(inputs);
        var receiptPath = selection.BuildReceipt ?? TokenEvidence.BuildPath(options.WorkDirectory);
        Directory.CreateDirectory(options.WorkDirectory);
        using var gate = new FileStream(Path.Combine(options.WorkDirectory, ".token-build.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        var sdk = await DotnetSdk.DiscoverAsync(options.RepositoryRoot, cancellationToken);
        if (sdk.Version != extraction.Sdk)
            throw new InvalidDataException($"Build SDK '{sdk.Version}' differs from extracted SDK '{extraction.Sdk}'.");

        var invocationHash = selection.BuildArguments is { } command
            ? TokenEvidence.Hash(TokenEvidence.Utf8.GetBytes(TokenEvidence.Json(command))) : null;
        TokenBuildReceipt? previous = File.Exists(receiptPath) ? TokenEvidence.Read<TokenBuildReceipt>(receiptPath) : null;
        var sameSource = previous is { SchemaVersion: 1 } && previous.Repository == extraction.Repository &&
            previous.SourceCommit == source.Head && previous.Sdk == sdk.Version && previous.BuildInvocationSha256 == invocationHash;
        if (sameSource && TryReuse(inputs, previous!))
            return receiptPath;

        sdk.Register();
        var folder = Directory.CreateTempSubdirectory("atomui-token-build-");
        try
        {
            var compilerHashes = new Dictionary<string, string>(StringComparer.Ordinal);
            var evaluated = new Dictionary<string, ProjectFacts>(StringComparer.Ordinal);
            foreach (var input in inputs)
            {
                var facts = await sdk.EvaluateAsync(input.Project, input.Framework, cancellationToken, input.Configuration);
                Match(input, facts);
                evaluated.Add(input.Name, facts);
            }

            if (selection.BuildArguments is { } requested)
            {
                await BuildAsync(requested, inputs);
            }
            else
            {
                foreach (var input in inputs)
                {
                    if (compilerHashes.TryGetValue(input.TargetPath, out var priorHash) && File.Exists(input.TargetPath) &&
                        TokenEvidence.HashFile(input.TargetPath) == priorHash)
                        continue;
                    await BuildAsync(["build", input.Project, "-c", input.Configuration, "-f", input.Framework,
                        "--no-incremental", "-nologo"], inputs.Where(e => e.Framework == input.Framework &&
                        e.Configuration == input.Configuration).ToArray());
                }
            }

            var assemblies = inputs.Select(input =>
            {
                if (!compilerHashes.TryGetValue(input.TargetPath, out var hash))
                    throw new InvalidDataException($"Build record does not prove '{input.TargetPath}' was produced by the compiler in this build.");
                var compiled = Collect(input, evaluated[input.Name]);
                if (compiled.Target.Sha256 != hash)
                    throw new InvalidDataException($"Compiler output changed before recording '{input.TargetPath}'.");
                return compiled;
            }).ToArray();

            async Task BuildAsync(string[] args, ExtractedAssembly[] candidates)
            {
                var log = Path.Combine(folder.FullName, Guid.NewGuid().ToString("N") + ".binlog");
                var result = await TokenProcess.DotnetAsync(options.RepositoryRoot,
                    [..args, $"-bl:{log};ProjectImports=None"], cancellationToken);
                if (result.Code != 0)
                    throw new InvalidDataException($"Token build failed ({result.Code}).\n{result.Output}{result.Error}");
                foreach (var compiled in CompiledOutputs(log, cancellationToken))
                {
                    foreach (var input in candidates.Where(e => PhysicalProject(e.Project) == PhysicalProject(compiled.Project) &&
                                 File.Exists(e.TargetPath)))
                    {
                        var actual = TokenEvidence.HashFile(input.TargetPath);
                        if (actual == TokenEvidence.HashFile(compiled.Output))
                            compilerHashes[input.TargetPath] = actual;
                    }
                }
            }
            if (source != await SourceIdentity.ReadAsync(options, allowDirty: false, requireCleanCommit: true))
                throw new InvalidDataException("Source commit moved during Token build capture.");
            foreach (var product in partition.Selected)
                TokenEvidence.Select(extraction, options.WorkDirectory, product);
            if (TokenEvidence.LoadExtraction(options, partition.Config, source) is { } current &&
                TokenEvidence.Json(current) != TokenEvidence.Json(extraction))
                throw new InvalidDataException("Extraction evidence changed during Token build capture.");

            var retained = sameSource ? previous!.Assemblies.Where(p => !assemblies.Any(a => a.Name == p.Name)).ToArray() : [];
            var receipt = new TokenBuildReceipt(1, extraction.Repository, source.Head!, sdk.Version,
                assemblies.Concat(retained).OrderBy(a => a.Name, StringComparer.Ordinal).ToArray(), invocationHash);
            Directory.CreateDirectory(Path.GetDirectoryName(receiptPath)!);
            var temporary = receiptPath + ".stage-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temporary, TokenEvidence.Json(receipt), TokenEvidence.Utf8);
                File.Move(temporary, receiptPath, overwrite: true);
            }
            finally { File.Delete(temporary); }
            return receiptPath;
        }
        finally { folder.Delete(recursive: true); }
    }

    public static BuiltAssembly[] Verify(TokenBuildReceipt receipt, ExtractionReceipt extraction, ExtractedAssembly[] inputs)
    {
        if (receipt.SchemaVersion != 1 || receipt.Repository != extraction.Repository ||
            receipt.SourceCommit != extraction.SourceCommit || receipt.Sdk != extraction.Sdk)
            throw new InvalidDataException("Token build source commit or SDK mismatch. Capture a build at the extracted source commit.");
        return inputs.Select(input =>
        {
            var built = receipt.Assemblies.SingleOrDefault(a => a.Name == input.Name)
                ?? throw new InvalidDataException($"Missing build evidence for '{input.Name}'.");
            if (built.Framework != input.Framework)
                throw new InvalidDataException($"Token build TFM mismatch for '{input.Name}': built '{built.Framework}', extracted '{input.Framework}'.");
            if (built.Configuration != input.Configuration)
                throw new InvalidDataException($"Token build configuration mismatch for '{input.Name}': built '{built.Configuration}', extracted '{input.Configuration}'.");
            if (built.Project != input.Project || built.Target.Path != input.TargetPath || built.Assets.Path != input.AssetsPath ||
                built.RuntimeIdentifier != input.RuntimeIdentifier)
                throw new InvalidDataException($"Token build project, runtime or TargetPath mismatch for '{input.Name}'.");
            foreach (var file in built.RuntimeFiles.Concat(built.ProjectOutputs).Prepend(built.Assets).Prepend(built.Target).Distinct())
                TokenEvidence.RequireHash(file.Path, file.Sha256);
            return built;
        }).ToArray();
    }

    private static bool TryReuse(ExtractedAssembly[] inputs, TokenBuildReceipt receipt)
    {
        try
        {
            Verify(receipt, new ExtractionReceipt(1, receipt.Repository, receipt.SourceCommit, receipt.Sdk, inputs), inputs);
            return true;
        }
        catch (InvalidDataException) { return false; }
    }

    private static void Match(ExtractedAssembly input, ProjectFacts project)
    {
        if (project.AssemblyName != input.Name || project.Framework != input.Framework ||
            project.Configuration != input.Configuration || project.RuntimeIdentifier != input.RuntimeIdentifier ||
            Path.GetFullPath(project.TargetPath) != input.TargetPath || Path.GetFullPath(project.Assets) != input.AssetsPath)
            throw new InvalidDataException($"Evaluated build setting or product output for '{input.Project}' differs from extraction.");
    }

    private static BuiltAssembly Collect(ExtractedAssembly input, ProjectFacts expected)
    {
        var target = FileStamp(input.TargetPath);
        var info = TokenMetadata.Read(target.Path);
        if (info.ReferenceOnly || info.Name.Name != input.Name)
            throw new InvalidDataException($"'{target.Path}' is not the runtime assembly '{input.Name}'.");
        if (info.Configuration is not null && info.Configuration != input.Configuration)
            throw new InvalidDataException($"Assembly configuration mismatch for '{target.Path}'.");
        if (info.FrameworkMoniker is not null && info.FrameworkMoniker != expected.TargetFrameworkMoniker)
            throw new InvalidDataException($"Assembly TFM mismatch for '{target.Path}': expected '{expected.TargetFrameworkMoniker}', actual '{info.FrameworkMoniker}'.");
        var directory = Path.GetDirectoryName(target.Path)!;
        var assets = ReadAssets(input);
        var local = Directory.EnumerateFiles(directory, "*.dll", SearchOption.TopDirectoryOnly)
            .Where(path => path != target.Path).Order(StringComparer.Ordinal).Select(FileStamp).ToArray();
        return new BuiltAssembly(input.Name, input.Project, input.Framework, input.Configuration, input.RuntimeIdentifier, target,
            FileStamp(input.AssetsPath), assets, local);
    }

    private static BuildFile[] ReadAssets(ExtractedAssembly input)
    {
        using var assets = JsonDocument.Parse(File.ReadAllBytes(input.AssetsPath));
        var root = assets.RootElement;
        var targets = root.GetProperty("targets");
        var key = input.RuntimeIdentifier.Length == 0 ? input.Framework : $"{input.Framework}/{input.RuntimeIdentifier}";
        if (!targets.TryGetProperty(key, out var current))
            throw new InvalidDataException($"'{input.AssetsPath}' has no runtime asset target '{key}'.");
        var folders = root.GetProperty("packageFolders").EnumerateObject().Select(f => f.Name).ToArray();
        var libraries = root.GetProperty("libraries");
        var rid = input.RuntimeIdentifier.Length == 0 ? RuntimeInformation.RuntimeIdentifier : input.RuntimeIdentifier;
        var files = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var target in current.EnumerateObject())
        {
            var library = libraries.GetProperty(target.Name);
            if (library.GetProperty("type").GetString() != "package")
                continue;
            var prefix = library.GetProperty("path").GetString()!;
            foreach (var section in new[] { "runtime", "native" })
            {
                if (!target.Value.TryGetProperty(section, out var entries))
                    continue;
                foreach (var entry in entries.EnumerateObject().Where(e => !e.Name.EndsWith("/_._", StringComparison.Ordinal)))
                    Add(entry.Name);
            }
            if (target.Value.TryGetProperty("runtimeTargets", out var runtime))
            {
                foreach (var entry in runtime.EnumerateObject().Where(e =>
                    e.Value.GetProperty("rid").GetString() == rid && !e.Name.EndsWith("/_._", StringComparison.Ordinal)))
                    Add(entry.Name);
            }

            void Add(string file)
            {
                var path = folders.Select(folder => Path.GetFullPath(Path.Combine(folder, prefix, file))).FirstOrDefault(File.Exists)
                    ?? throw new InvalidDataException($"Missing runtime asset '{file}' from '{target.Name}'.");
                files.Add(path);
            }
        }
        foreach (var suffix in new[] { ".deps.json", ".runtimeconfig.json" })
        {
            var path = Path.ChangeExtension(input.TargetPath, suffix);
            if (File.Exists(path))
                files.Add(path);
        }
        return files.Select(FileStamp).ToArray();
    }

    private static string PhysicalProject(string path) =>
        Path.Combine(PublicationPath.PhysicalDirectory(Path.GetDirectoryName(path)!), Path.GetFileName(path));

    private static BuildFile FileStamp(string path) => new(path, TokenEvidence.HashFile(path));

    private static (string Project, string Output)[] CompiledOutputs(string log, CancellationToken cancellationToken)
    {
        var buildAssembly = Assembly.Load("Microsoft.Build");
        var source = buildAssembly.GetType("Microsoft.Build.Logging.BinaryLogReplayEventSource", throwOnError: true)!;
        var replay = (IEventSource)Activator.CreateInstance(source)!;
        var projects = new Dictionary<(int Node, int Project), string>();
        var outputs = new Dictionary<(int Node, int Project, int Task), (string Project, string Output)>();
        var successful = new List<(string Project, string Output)>();
        replay.ProjectStarted += (_, e) =>
        {
            if (e.BuildEventContext is { } context && !string.IsNullOrEmpty(e.ProjectFile))
                projects[(context.NodeId, context.ProjectContextId)] = e.ProjectFile;
        };
        replay.MessageRaised += (_, e) =>
        {
            if (e is not TaskCommandLineEventArgs { TaskName: "Csc", BuildEventContext: { } context } command ||
                !projects.TryGetValue((context.NodeId, context.ProjectContextId), out var project))
                return;
            var match = CompilerOutput().Match(command.CommandLine);
            if (match.Success)
            {
                var value = match.Groups["quoted"].Success ? match.Groups["quoted"].Value : match.Groups["plain"].Value;
                outputs[(context.NodeId, context.ProjectContextId, context.TaskId)] =
                    (project, Path.GetFullPath(value, Path.GetDirectoryName(project)!));
            }
        };
        replay.TaskFinished += (_, e) =>
        {
            if (e.Succeeded && e.TaskName == "Csc" && e.BuildEventContext is { } context &&
                outputs.TryGetValue((context.NodeId, context.ProjectContextId, context.TaskId), out var output) && File.Exists(output.Output))
                successful.Add(output);
        };
        source.GetMethod("Replay", [typeof(string), typeof(CancellationToken)])!.Invoke(replay, [log, cancellationToken]);
        return successful.ToArray();
    }

    [GeneratedRegex("""(?:^|\s)[/-]out:(?:"(?<quoted>[^"]+)"|(?<plain>[^\s"]+))""", RegexOptions.CultureInvariant)]
    private static partial Regex CompilerOutput();
}
