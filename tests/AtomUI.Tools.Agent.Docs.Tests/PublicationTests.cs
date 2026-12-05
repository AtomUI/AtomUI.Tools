using System.Text;
using System.Text.Json;
using AtomUI.Tools.Agent.Docs.Publish;
using AtomUI.Tools.Agent.Docs.Render;
using AtomUI.Tools.Agent.Knowledge;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed partial class PublicationTests(ITestOutputHelper output)
{
    [Fact]
    public async Task FullAndSparseBackfillsProduceTheSameFileSetAndBytes()
    {
        using var fixture = new Fixture();
        var repo = fixture.FakeSource("Core");
        var other = fixture.FakeSource("Other");
        var library = fixture.Path("library");
        fixture.Manifest(repo, "Core", "6.1.4");
        await fixture.Ok("generate", repo, library, "--allow-dirty");
        fixture.Manifest(repo, "Core", "7.0.0");
        await fixture.Ok("generate", repo, library, "--allow-dirty");
        fixture.Manifest(other, "Other", "1.0.0");
        await fixture.Ok("generate", other, library, "--allow-dirty");
        File.WriteAllText(fixture.Path("library/README.md"), "keep");
        var original = fixture.Tree(library);
        var catalog = new[] { "manifest.json", "llms.txt", "Core/manifest.json", "Core/6.1.4/manifest.json", "Core/7.0.0/manifest.json", "Other/manifest.json" };
        fixture.Checkout(library, "phase-one", catalog);
        fixture.Manifest(repo, "Core", "6.1.5");
        var planned = await fixture.Ok("plan", repo, fixture.Path("phase-one"), "--publish");
        using var plan = JsonDocument.Parse(planned.Output);
        var augmentation = plan.RootElement.GetProperty("publishReadPaths").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Assert.Contains("Core/7.0.0/llms.txt", augmentation);
        Assert.DoesNotContain("Other/1.0.0/bundle.json", augmentation);
        var paths = catalog.Concat(augmentation)
            .Concat(plan.RootElement.GetProperty("readPaths").EnumerateArray().Select(x => x.GetString()!)).Distinct(StringComparer.Ordinal).ToArray();
        fixture.Checkout(library, "sparse", paths);
        fixture.Checkout(library, "second-full", original.Keys);
        var savedPlan = fixture.Path("plan.json");
        File.WriteAllText(savedPlan, planned.Output);
        var records = new List<KeyValuePair<string, string>[]>();
        foreach (var root in new[] { library, fixture.Path("second-full"), fixture.Path("sparse") })
        {
            var before = fixture.Tree(root);
            var extra = root == fixture.Path("sparse") ? new[] { "--plan", savedPlan } : [];
            await fixture.Ok(["generate", repo, root, "--allow-dirty", ..extra]);
            var after = fixture.Tree(root);
            await fixture.Ok(["verify", repo, root, "--allow-dirty", ..extra]);
            Assert.Equal(after, fixture.Tree(root));
            Assert.Equal(before["Core/7.0.0/bundle.json"], after["Core/7.0.0/bundle.json"]);
            records.Add(after.Where(pair => !before.TryGetValue(pair.Key, out var old) || old != pair.Value).ToArray());
            var bytes = File.ReadAllBytes(System.IO.Path.Combine(root, "Core/6.1.5/bundle.json"));
            var bundle = BundleJsonReader.Read(Encoding.UTF8.GetString(bytes));
            Assert.Equal("6.1.4", bundle.Provenance.SinceBase);
            Assert.Null(bundle.Provenance.SourceCommit);
            Assert.DoesNotContain(after.Keys, p => p.Contains("tokens-", StringComparison.Ordinal));
        }
        Assert.Equal(records[0], records[1]);
        Assert.Equal(records[0], records[2]);
        Assert.Equal("keep", File.ReadAllText(fixture.Path("library/README.md")));
        Assert.Contains("7.0.0", File.ReadAllText(fixture.Path("library/Core/llms.txt")), StringComparison.Ordinal);
        var normalAgain = await fixture.Run("generate", repo, library, "--allow-dirty");
        Assert.NotEqual(0, normalAgain.ExitCode);
        Assert.Contains("already published", normalAgain.Error, StringComparison.Ordinal);

        output.WriteLine(planned.Output);
        output.WriteLine($"Full[2] and sparse[1] change the same {records[0].Length} paths.");
        foreach (var item in records[0])
        {
            var fullBytes = File.ReadAllBytes(System.IO.Path.Combine(fixture.Path("second-full"), item.Key));
            var sparseBytes = File.ReadAllBytes(System.IO.Path.Combine(fixture.Path("sparse"), item.Key));
            Assert.Equal(fullBytes, sparseBytes);
            Assert.Equal(fullBytes, File.ReadAllBytes(System.IO.Path.Combine(library, item.Key)));
            output.WriteLine($"{item.Value}  {item.Key}");
        }
        foreach (var common in new[] { "llms.txt", "manifest.json" })
        {
            var full = File.ReadAllBytes(System.IO.Path.Combine(library, common));
            Assert.Equal(full, File.ReadAllBytes(System.IO.Path.Combine(fixture.Path("sparse"), common)));
        }

        if (Environment.GetEnvironmentVariable("ATOMUI_M5_INDEX_EVIDENCE") is { Length: > 0 } evidence)
        {
            var captured = new[] { "llms.txt", "Core/llms.txt", "Core/llms-en.txt", "Core/6.1.5/llms.txt", "Core/6.1.5/llms-en.txt" };
            foreach (var relative in captured)
            {
                var destination = System.IO.Path.Combine(evidence, relative);
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination)!);
                File.Copy(System.IO.Path.Combine(library, relative), destination, overwrite: true);
            }
        }

        var docs = fixture.Path("library/Core/6.1.5/controls/button/index-cn.md");
        File.AppendAllText(docs, "\nTampered.");
        var bad = await fixture.Run("verify", repo, library, "--allow-dirty");
        Assert.NotEqual(0, bad.ExitCode);
        Assert.Contains("Stale generated file", bad.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RerenderPreservesRawBundleAndRepairsVersionPages()
    {
        using var fixture = new Fixture();
        var repo = fixture.FakeSource("Core");
        var library = fixture.Path("lib");
        fixture.Manifest(repo, "Core", "6.1.4");
        await fixture.Ok("generate", repo, library, "--allow-dirty");
        var bundlePath = fixture.Path("lib/Core/6.1.4/bundle.json");
        File.WriteAllText(bundlePath, File.ReadAllText(bundlePath).Replace("\n", "\r\n", StringComparison.Ordinal));
        var originalBundle = File.ReadAllBytes(bundlePath);
        var manifestPath = fixture.Path("lib/Core/6.1.4/manifest.json");
        File.WriteAllText(manifestPath, File.ReadAllText(manifestPath)
            .Replace("\"name\": \"atomui-agent-docs\"", "\"name\": \"previous-renderer\"", StringComparison.Ordinal));
        var oldManifest = File.ReadAllBytes(manifestPath);
        var page = fixture.Path("lib/Core/6.1.4/controls/button/index-en.md");
        File.WriteAllText(page, "Old renderer page\n");
        File.WriteAllText(fixture.Path("lib/Core/6.1.4/controls/stale.md"), "remove");
        File.WriteAllText(fixture.Path("lib/Core/6.1.4/README.md"), "keep");
        Directory.Delete(repo, recursive: true);
        await fixture.Ok("generate", "--rerender", library, "--product", "Core", "--product-version", "6.1.4",
            "--package-output", fixture.Path("package"));
        await fixture.Ok("verify", "--rerender", library, "--product", "Core", "--product-version", "6.1.4");
        Assert.Equal(originalBundle, File.ReadAllBytes(bundlePath));
        Assert.Equal(originalBundle, File.ReadAllBytes(fixture.Path("package/bundle.json")));
        Assert.Equal("keep", File.ReadAllText(fixture.Path("lib/Core/6.1.4/README.md")));
        Assert.False(File.Exists(fixture.Path("lib/Core/6.1.4/controls/stale.md")));
        Assert.False(File.Exists(fixture.Path("package/Core/manifest.json")));
        Assert.Contains("# Button", File.ReadAllText(page), StringComparison.Ordinal);
        using var old = JsonDocument.Parse(oldManifest);
        using var updated = JsonDocument.Parse(File.ReadAllBytes(manifestPath));
        Assert.Equal(old.RootElement.GetProperty("bundle").GetRawText(), updated.RootElement.GetProperty("bundle").GetRawText());
        Assert.Equal("atomui-agent-docs", updated.RootElement.GetProperty("generator").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("llms.txt")]
    [InlineData("Zebra/1.0.0/manifest.json")]
    public async Task FailureRestoresExistingIndexesAndNoCandidateVersions(string failurePath)
    {
        using var fixture = new Fixture();
        var repo = fixture.FakeSource("Core");
        var root = fixture.Path("lib");
        fixture.Manifest(repo, "Core", "1.0.0");
        await fixture.Ok("generate", repo, root, "--allow-dirty");
        var old = fixture.Tree(root);
        var snapshot = new PublicationSnapshot(root, sparse: false);
        var core = RenderedVersion.Build(Fixture.Bundle("Core", "1.0.1"));
        var zebra = RenderedVersion.Build(Fixture.Bundle("Zebra", "1.0.0"));
        var candidate = snapshot.Prepare([core, zebra], PublishMode.New);
        var observed = new List<string>();
        Assert.Throws<IOException>(() => PublishTransaction.Commit(snapshot, candidate, PublishMode.New, beforeChange: path =>
        {
            if (path == failurePath)
                throw new IOException("Injected publication failure.");
            observed.Add(path);
        }));
        Assert.NotEmpty(observed);
        Assert.Equal(old, fixture.Tree(root));
        Assert.False(Directory.Exists(fixture.Path("lib/Core/1.0.1")));
        Assert.False(Directory.Exists(fixture.Path("lib/Zebra")));
        PublishTransaction.Commit(snapshot, candidate, PublishMode.New);
        Assert.True(File.Exists(fixture.Path("lib/Zebra/1.0.0/bundle.json")));
    }

    [Fact]
    public async Task CleanDualRepositoryRunAndForceRebuildUseActualHead()
    {
        using var fixture = new Fixture();
        await fixture.Source.PrepareAsync();
        var first = fixture.Path("First");
        var second = fixture.Path("Second");
        fixture.ProductConfig(first, "First", "First.csproj", level: "L1");
        fixture.ProductConfig(second, "Second", "Second.csproj", level: "L2", ignored: ["Fixture.First"]);
        var firstHead = fixture.Detached(first, "first");
        fixture.Detached(second, "second-no-narrative");

        var root = fixture.Path("dual");
        var before = fixture.Tree(root);
        var failure = await fixture.Run("run", root, second, first);
        Assert.NotEqual(0, failure.ExitCode);
        Assert.Contains("narrative", failure.Error, StringComparison.Ordinal);
        Assert.Equal(before, fixture.Tree(root));
        fixture.ProductConfig(second, "Second", "Second.csproj", level: "L1", ignored: ["Fixture.First"]);
        var secondHead = fixture.Detached(second, "second-ready");
        var good = await fixture.Ok("run", root, second, first);
        const string version = "2.0.0-preview.2";
        Assert.Equal(new[] { $"First/{version}", $"Second/{version}" }, good.Output.Trim().Split('\n'));
        var firstPath = fixture.Path($"dual/First/{version}/bundle.json");
        var secondDocument = BundleJsonReader.Read(File.ReadAllText(fixture.Path($"dual/Second/{version}/bundle.json")));
        Assert.Equal(firstHead, BundleJsonReader.Read(File.ReadAllText(firstPath)).Provenance.SourceCommit);
        Assert.Equal(secondHead, secondDocument.Provenance.SourceCommit);
        Assert.Contains(secondDocument.Dependencies, d => d.Product == "First" && d.ProductVersion == version);
        var oldFirst = File.ReadAllBytes(firstPath);
        fixture.EditArchivedSummary("dual", "First", version);
        var altered = File.ReadAllBytes(firstPath);
        Assert.NotEqual(Encoding.UTF8.GetString(oldFirst), Encoding.UTF8.GetString(altered));
        var wrong = await fixture.Run("generate", first, root, "--force", "--source-commit", new string('a', 40));
        Assert.NotEqual(0, wrong.ExitCode);
        Assert.Equal(altered, File.ReadAllBytes(firstPath));
        await fixture.Ok("generate", first, root, "--force");
        Assert.Equal(oldFirst, File.ReadAllBytes(firstPath));

        File.AppendAllText(fixture.Path("First/First.cs"), "\n// dirty\n");
        var dirty = await fixture.Run("run", fixture.Path("dirty"), first);
        Assert.NotEqual(0, dirty.ExitCode);
        Assert.Contains("Dirty source", dirty.Error, StringComparison.Ordinal);
        Assert.Empty(fixture.Tree(fixture.Path("dirty")));
        await fixture.Ok("run", fixture.Path("dirty"), first, "--allow-dirty");
        var rehearsal = BundleJsonReader.Read(File.ReadAllText(fixture.Path($"dirty/First/{version}/bundle.json")));
        Assert.Null(rehearsal.Provenance.SourceCommit);
        output.WriteLine($"First HEAD {firstHead}; Second HEAD {secondHead}; two products ordered in one run; force rebuilt from original HEAD.");
    }

    [Fact]
    public void PageFactsAndExternalUrlsArePortable()
    {
        var bundle = Fixture.Bundle("Core", "1.0.0");
        var control = bundle.Components[0];
        control.SemanticParts.Add(new SemanticPartKnowledge { Name = "Indicator", Customization = "style" });
        control.AbstractTemplate = new AbstractTemplateKnowledge { Theme = "Default", Root = new TemplateNodeKnowledge { Type = "Panel", Truncated = true } };
        control.TemplateParts.Add(new TemplatePartKnowledge { Name = "PART_Indicator", Type = "Panel" });
        control.Properties.Add(new PropertyKnowledge { Name = "Value", Id = "P:Fixture.Dependency.Value", DeclaredBy = "T:Fixture.Dependency@1.1.0" });
        bundle.ExternalTypes.Add(new ExternalTypeKnowledge { Id = "T:Fixture.Dependency", Product = "Provider", ProductVersion = "1.2.0" });
        bundle.TokenVariants = [new() { Id = "light", Featured = true, Dimensions = [new("mode", "Light")] }, new() { Id = "hidden" }];
        bundle.GlobalTokens.Add(new GlobalTokenKnowledge { Assembly = "Core.Controls", Layer = "seed", Name = "Primary", Type = "int",
            Values = [new() { Variant = "light", Value = "4" }, new() { Variant = "hidden", Value = "42" }] });
        bundle.StandaloneControlTokens.Add(new ControlTokensKnowledge { Assembly = "Core.Controls", Id = "T:Fixture.Independent",
            Tokens = [new() { Name = "Padding", Type = "int" }] });
        bundle.ExternalTokenValues.Add(new ExternalTokenValuesKnowledge { TokenSet = "T:Fixture.ExternalTokens", Product = "Provider", ProductVersion = "1.2.0",
            Values = [new() { Token = "Width", Values = [new() { Variant = "light", Value = "6" }] }] });
        var model = new DocumentPages(bundle);
        var index = model.Entries[0].Index.Single(p => p.Language == "en").Content;
        Assert.Contains("Dependency (Provider 1.2.0)", index, StringComparison.Ordinal);
        var semantic = model.Entries[0].Semantic.Single(p => p.Language == "en").Content;
        Assert.Contains("internal-observable", semantic, StringComparison.Ordinal);
        Assert.Contains("(truncated)", semantic, StringComparison.Ordinal);
        Assert.DoesNotContain("## When to use", index, StringComparison.Ordinal);
        var provider = new Uri("https://docs.example.org/provider/1.2.0/tokens-en.md");
        bundle.ExternalTokenValues[0].Url = provider.AbsoluteUri;
        bundle.ExternalTypes[0].Url = "file:///private/fixture";
        var artifact = RenderedVersion.Build(BundleJsonReader.Read(BundleJsonWriter.Write(bundle)));
        var tokens = LibraryJson.ReadText(artifact.Files["tokens-en.md"]);
        Assert.DoesNotContain("file://", LibraryJson.ReadText(artifact.Files["controls/button/index-en.md"]), StringComparison.Ordinal);
        Assert.Contains("[ExternalTokens (Provider 1.2.0)](" + provider + ")", tokens, StringComparison.Ordinal);
        Assert.Contains(" | Light |", tokens, StringComparison.Ordinal);
        Assert.DoesNotContain("42", tokens, StringComparison.Ordinal);
        Assert.Contains("Independent", tokens, StringComparison.Ordinal);
    }
}
