using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using AtomUI.Tools.Agent.Docs.Publish;
using AtomUI.Tools.Agent.Knowledge;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed partial class PublicationTests
{
    internal sealed class Fixture : IDisposable
    {
        public ExtractionFixture Source { get; } = new();
        public string Path(string relative) => System.IO.Path.Combine(Source.Root, relative);
        public void Dispose() => Source.Dispose();

        public async Task<(int ExitCode, string Output, string Error)> Run(params string[] args) =>
            await Source.RunDotnetAsync([typeof(Program).Assembly.Location, ..args], TestContext.Current.CancellationToken);

        public async Task<(int ExitCode, string Output, string Error)> Ok(params string[] args)
        {
            var result = await Run(args);
            Assert.True(result.ExitCode == 0, result.Error + "\n" + result.Output);
            return result;
        }

        public SortedDictionary<string, string> Tree(string root) => new(Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToDictionary(file =>
                System.IO.Path.GetRelativePath(root, file), file => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file))),
                StringComparer.Ordinal) : new Dictionary<string, string>(), StringComparer.Ordinal);

        public string FakeSource(string product)
        {
            var source = Path("source-" + product);
            ProductConfig(source, product, "Fake.csproj", "L1");
            return source;
        }

        public void ProductConfig(string source, string product, string project, string level, string[]? ignored = null)
        {
            var real = project != "Fake.csproj";
            Write(source, ".gitignore", "bin/\nobj/\n.agent-docs/\n");
            var assembly = real ? "Fixture." + product : product + ".Controls";
            var config = new
            {
                standard = 1, repository = "Fixture/" + product, projects = new[] { project }, ignoredAssemblies = ignored ?? [],
                products = new[] { new { id = product, displayName = product, languages = new[] { "cn", "en" }, defaultLanguage = "cn",
                    level, visibility = "public", description = new { cn = "测试产品", en = "Fixture product" }, assemblies = new[] { assembly } } },
            };
            Write(source, "docs/agent/agent.config.json", JsonSerializer.Serialize(config));
        }

        public void Manifest(string root, string product, string version)
        {
            var bundle = Bundle(product, version);
            var manifest = new KnowledgeDocument
            {
                Assembly = new AssemblyKnowledge { Name = product + ".Controls", Version = version, PackageId = product + ".Pkg" },
                Extractor = bundle.Provenance.Extractor,
                Components = bundle.Components
            };
            Write(root, ".agent-docs/knowledge/component.knowledge.json", KnowledgeJsonWriter.Write(manifest));
        }

        public static BundleDocument Bundle(string product, string version) => new()
        {
            Product = new BundleProduct { Id = product, DisplayName = product, Description = LocalizedText.Of("en", "Fixture product"),
                Languages = ["cn", "en"], DefaultLanguage = "cn", Visibility = "public" },
            Provenance = new BundleProvenance { Product = product, Version = version, Repository = "Fixture/" + product, ConformanceLevel = "L1",
                Extractor = new ExtractorKnowledge { Name = "Fixture", Version = "1.0.0" } },
            Assemblies = [new() { Name = product + ".Controls", PackageId = product + ".Pkg" }],
            Components = [new() { Id = "T:Fixture.Button", Name = "Button", Namespace = "Fixture", Kind = "control",
                Category = "general", Summary = "An example button.", Assembly = product + ".Controls",
                LocalizedSummary = LocalizedText.Of("en", "An example button.") }]
        };

        private static void Write(string root, string path, string content)
        {
            var full = System.IO.Path.Combine(root, path);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
        }

        public void Checkout(string library, string name, IEnumerable<string> paths)
        {
            var git = Path("catalog.git");
            if (!Directory.Exists(git))
            {
                Git(null, "init", "--bare", git);
                Git(null, $"--git-dir={git}", $"--work-tree={library}", "add", "--force", "--", ".");
            }
            var prefix = Directory.CreateDirectory(Path(name)).FullName + System.IO.Path.DirectorySeparatorChar;
            Git(string.Join('\0', paths) + "\0", $"--git-dir={git}", $"--work-tree={library}", "checkout-index", "--stdin", "-z", $"--prefix={prefix}");
        }

        public string Detached(string source, string label)
        {
            var name = System.IO.Path.GetFileName(source);
            var inline = source == Source.Root;
            var metadata = inline ? Path(".git") : Path(name + ".git");
            if (!Directory.Exists(metadata))
            {
                Git(null, "init", "--bare", metadata);
                Git(null, $"--git-dir={metadata}", "config", "core.bare", "false");
                Git(null, $"--git-dir={metadata}", "config", "core.worktree", source);
                if (!inline)
                    File.WriteAllText(System.IO.Path.Combine(source, ".git"), $"gitdir: {metadata}\n");
            }
            Git(null, "-C", source, "add", "-A");
            var tree = Git(null, "-C", source, "write-tree");
            var sha = Git(null, "-C", source, "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit-tree", tree, "-m", label);
            Git(null, "-C", source, "update-ref", "--no-deref", "HEAD", sha);
            return sha;
        }

        public void EditArchivedSummary(string directory, string product, string version)
        {
            var path = Path($"{directory}/{product}/{version}");
            var manifestPath = System.IO.Path.Combine(path, "manifest.json");
            var bundlePath = System.IO.Path.Combine(path, "bundle.json");
            var bundle = BundleJsonReader.Read(File.ReadAllText(bundlePath));
            bundle.Components[0].Summary = "Defective extracted summary.";
            bundle.Components[0].LocalizedSummary = LocalizedText.Of("en", bundle.Components[0].Summary!);
            var bytes = LibraryJson.Encode(BundleJsonWriter.Write(bundle));
            File.WriteAllBytes(bundlePath, bytes);
            var manifest = LibraryJson.Read<VersionManifest>(File.ReadAllBytes(manifestPath), manifestPath);
            File.WriteAllBytes(manifestPath, LibraryJson.Write(manifest with { Bundle = LibraryJson.Hash("bundle.json", bytes) }));
        }

        private static string Git(string? input, params string[] args)
        {
            var start = new ProcessStartInfo("git") { RedirectStandardInput = input is not null, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in args)
                start.ArgumentList.Add(argument);
            using var git = Process.Start(start)!;
            if (input is not null)
            {
                git.StandardInput.Write(input);
                git.StandardInput.Close();
            }
            var stdout = git.StandardOutput.ReadToEnd();
            var stderr = git.StandardError.ReadToEnd();
            git.WaitForExit();
            Assert.True(git.ExitCode == 0, stdout + stderr);
            return stdout.Trim();
        }
    }
}
