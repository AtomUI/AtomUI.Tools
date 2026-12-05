using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.Docs.I18n;
using AtomUI.Tools.Agent.Docs.Input.Merge;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed class KnowledgeBundleCommandTests(ITestOutputHelper output)
{
    [Fact]
    public async Task FullAndSparseGitCheckoutProduceIdenticalBundles()
    {
        using var fixture = new Fixture();
        var catalog = fixture.CatalogPaths;
        fixture.GitCheckout("phase-one", catalog);
        var plan = await fixture.Run("plan", fixture.Path("phase-one"));
        Success(plan);
        Assert.Equal(plan.Output, (await fixture.Run("plan", fixture.Library)).Output);
        using var json = JsonDocument.Parse(plan.Output);
        var readPaths = json.RootElement.GetProperty("readPaths").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Assert.Equal(new[]
        {
            "Core/6.1.4/bundle.json", "Core/6.1.4/manifest.json", "Core/7.0.0/bundle.json", "Core/7.0.0/manifest.json",
            "Utilities/6.1.3/bundle.json", "Utilities/6.1.3/manifest.json"
        }, readPaths);
        Assert.Equal(new[] { "Core/6.1.5/", "Design/6.1.5/" },
            json.RootElement.GetProperty("writeDirectories").EnumerateArray().Select(x => x.GetString()));
        fixture.Write("plan.json", plan.Output);
        fixture.GitCheckout("sparse", catalog.Concat(readPaths));
        Assert.Equal(catalog.Concat(readPaths).Order(StringComparer.Ordinal), fixture.Files("sparse").Keys);
        var before = fixture.Files("library");
        var sparseBefore = fixture.Files("sparse");
        var full = await fixture.Run("bundle", fixture.Library, "--source-commit", new string('a', 40));
        Success(full);
        Assert.Contains("Missing.Pkg", full.Error, StringComparison.Ordinal);
        var expected = new Dictionary<string, byte[]>();
        foreach (var product in new[] { "Core", "Design" })
            expected.Add(product, fixture.BundleBytes(product));

        var repeatFull = await fixture.Run("bundle", fixture.Library, "--source-commit", new string('a', 40));
        Success(repeatFull);
        foreach (var (product, bytes) in expected)
            Assert.Equal(bytes, fixture.BundleBytes(product));

        for (var pass = 0; pass < 2; pass++)
        {
            var sparse = await fixture.Run("bundle", fixture.Path("sparse"), "--plan", fixture.Path("plan.json"),
                "--source-commit", new string('a', 40));
            Success(sparse);
            foreach (var (product, bytes) in expected)
                Assert.Equal(bytes, fixture.BundleBytes(product));
        }

        var core = fixture.ReadBundle("Core");
        Assert.Equal("6.1.4", core.Provenance.SinceBase);
        Assert.Equal(new string('a', 40), core.Provenance.SourceCommit);
        Assert.Equal(new[] { "Core.Controls", "Core.Helpers" }, core.Assemblies.Select(a => a.Name));
        Assert.Equal("6.1.4", Assert.Single(core.Components).Since);
        Assert.Equal("6.0.0", core.StandaloneControlTokens[0].Tokens[0].Since);
        Assert.Equal("6.1.5", core.StandaloneControlTokens[0].Tokens[1].Since);
        Assert.Empty(core.StandaloneControlTokens[0].Tokens[1].Values);
        Assert.Equal("Core.Controls", core.StandaloneControlTokens[0].Assembly);
        Assert.Equal("3", Assert.Single(core.GlobalTokens[0].Values).Value);
        Assert.Equal("6.1.3", core.Dependencies.Single(x => x.PackageId == "Utility.Pkg").ProductVersion);
        Assert.Null(core.Dependencies.Single(x => x.PackageId == "Missing.Pkg").ProductVersion);
        var design = fixture.ReadBundle("Design");
        Assert.Null(design.Provenance.SinceBase);
        Assert.Equal("6.1.5", Assert.Single(design.ExternalTypes).ProductVersion);
        Assert.Equal("Core", Assert.Single(design.Dependencies).Product);
        Assert.Equal("Core", Assert.Single(design.ExternalTokenValues).Product);
        Assert.Equal("9", Assert.Single(design.ExternalTokenValues[0].Values[0].Values).Value);
        Assert.Equal("7", Assert.Single(design.GlobalTokens[0].Values).Value);
        Assert.Equal(before, fixture.Files("library"));
        Assert.Equal(sparseBefore, fixture.Files("sparse"));

        output.WriteLine(plan.Output);
        foreach (var (product, bytes) in expected)
            output.WriteLine($"{product} full[2] = sparse[2], {bytes.Length} bytes, SHA-256 {Fixture.Hash(bytes)}");
    }

    [Theory]
    [InlineData("missing", "Core/6.1.4/bundle.json")]
    [InlineData("hash", "SHA-256 mismatch")]
    [InlineData("ownership", "belongs to 'Other/Owner'")]
    [InlineData("path", "Expected 'path' to be 'bundle.json'")]
    [InlineData("schema", "Unsupported schemaVersion")]
    [InlineData("version", "Expected 'version' to be '6.1.4'")]
    [InlineData("cycle", "Core -> Design -> Core")]
    [InlineData("snapshot", "tokens/Design/token-values.json")]
    [InlineData("variant", "undeclared variant")]
    [InlineData("tokenOwner", "Unable to uniquely assign Token set")]
    [InlineData("tokenDuplicate", "id 'T:Fixture.DetachedToken'")]
    [InlineData("extensions", "Conflicting extension")]
    [InlineData("duplicate", "Duplicate manifest")]
    [InlineData("unowned", "is not assigned to a product")]
    [InlineData("missingAssembly", "missing knowledge manifest for 'Core.Helpers'")]
    [InlineData("extractor", "differs from product")]
    [InlineData("dependencyConflict", "depends on conflicting 'Utility.Pkg' versions")]
    [InlineData("duplicateValue", "duplicate variant of 'Size'")]
    [InlineData("manifestVersion", "differs from product")]
    [InlineData("unselectedOwner", "conflicting owners")]
    [InlineData("write", "Unsafe bundle destination")]
    public async Task FailureLeavesPreviousOutputAndLibraryUntouched(string failure, string message)
    {
        using var fixture = new Fixture();
        Success(await fixture.Run("bundle", fixture.Library));
        var expected = fixture.BundleBytes("Core");
        switch (failure)
        {
            case "missing": File.Delete(fixture.Path("library/Core/6.1.4/bundle.json")); break;
            case "hash": File.AppendAllText(fixture.Path("library/Core/6.1.4/bundle.json"), " "); break;
            case "ownership": fixture.Archive("Core", "7.0.0", "Core.Pkg", "Other/Owner"); break;
            case "path": fixture.Update("library/Core/6.1.4/manifest.json", s => s.Replace("bundle.json", "../bundle.json")); break;
            case "schema": fixture.Update("library/Core/6.1.4/manifest.json", s => s.Replace("\"schemaVersion\":1", "\"schemaVersion\":2")); break;
            case "version": fixture.Update("library/Core/6.1.4/manifest.json", s => s.Replace("6.1.4", "6.1.3")); break;
            case "cycle": fixture.Core.Dependencies.Add(new DependencyKnowledge { PackageId = "Design.Pkg", Version = "6.1.5" }); fixture.Save(fixture.Core); break;
            case "snapshot":
                File.Delete(fixture.Path("repository/.agent-docs/tokens/Design/token-values.json"));
                fixture.Write("repository/.agent-docs/token-values.json", File.ReadAllText(fixture.Path("repository/.agent-docs/tokens/Core/token-values.json")));
                break;
            case "variant": fixture.Update("repository/.agent-docs/tokens/Design/token-values.json", s => s.Replace("\"light\":", "\"all\":")); break;
            case "tokenOwner":
                fixture.Core.Dependencies.RemoveAll(d => d.PackageId == "Missing.Pkg");
                fixture.Save(fixture.Core);
                fixture.Update("repository/.agent-docs/tokens/Design/token-values.json", s => s.Replace("Fixture.DetachedToken", "Fixture.UnknownToken"));
                break;
            case "tokenDuplicate":
                fixture.Core.Components[0].ControlTokens = fixture.Core.StandaloneControlTokens[0];
                fixture.Save(fixture.Core);
                break;
            case "extensions":
                fixture.Core.Extensions = [Fixture.Extension("first")];
                fixture.Helpers.Extensions = [Fixture.Extension("second")];
                fixture.Save(fixture.Core);
                fixture.Save(fixture.Helpers);
                break;
            case "duplicate":
                File.Copy(fixture.Path("repository/.agent-docs/knowledge/c.json.knowledge.json"),
                    fixture.Path("repository/.agent-docs/knowledge/duplicate.knowledge.json"));
                break;
            case "unowned": fixture.Save(Fixture.Manifest("Foreign", "Foreign.Pkg")); break;
            case "missingAssembly": File.Delete(fixture.Path("repository/.agent-docs/knowledge/Core.Helpers.knowledge.json")); break;
            case "extractor": fixture.Helpers.Extractor.Version = "2.0.0"; fixture.Save(fixture.Helpers); break;
            case "dependencyConflict":
                fixture.Helpers.Dependencies.Add(new DependencyKnowledge { PackageId = "Utility.Pkg", Version = "6.1.6" });
                fixture.Save(fixture.Helpers);
                break;
            case "duplicateValue":
                fixture.Update("repository/.agent-docs/tokens/Design/token-values.json", s => s.Replace("\"light\":\"7\"", "\"light\":\"7\",\"light\":\"8\""));
                break;
            case "manifestVersion": fixture.Helpers.Assembly.Version = "6.1.6"; fixture.Save(fixture.Helpers); break;
            case "unselectedOwner": fixture.Design.Assembly.PackageId = "Core.Pkg"; fixture.Save(fixture.Design); break;
            case "write":
                var blocked = fixture.Path("repository/.agent-docs/bundles/Design/6.1.5/bundle.json");
                File.Delete(blocked);
                Directory.CreateDirectory(blocked);
                fixture.Core.Components[0].Summary = "Changed; should not be written.";
                fixture.Save(fixture.Core);
                break;
        }

        var library = fixture.Files("library");
        var result = await fixture.Run("bundle", fixture.Library);
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(message, result.Error, StringComparison.Ordinal);
        Assert.Equal(expected, fixture.BundleBytes("Core"));
        Assert.Equal(library, fixture.Files("library"));
    }

    [Fact]
    public async Task SubsetUsesLibraryAndCatalogChangesInvalidatePlan()
    {
        using var fixture = new Fixture();
        var plan = await fixture.Run("plan", fixture.Library, "--product", "Design");
        Success(plan);
        Assert.Contains("Core/6.1.4/bundle.json", plan.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Core/7.0.0/", plan.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Utilities/", plan.Output, StringComparison.Ordinal);
        fixture.Write("saved.json", plan.Output);
        var merged = await fixture.Run("bundle", fixture.Library, "--product", "Design", "--plan", fixture.Path("saved.json"));
        Success(merged);
        Assert.Equal("6.1.4", Assert.Single(fixture.ReadBundle("Design").Dependencies).ProductVersion);
        Assert.False(File.Exists(fixture.Path("repository/.agent-docs/bundles/Core/6.1.5/bundle.json")));
        fixture.Update("library/Core/manifest.json", s => s + "\n");
        var stale = await fixture.Run("bundle", fixture.Library, "--product", "Design", "--plan", fixture.Path("saved.json"));
        Assert.NotEqual(0, stale.ExitCode);
        Assert.Contains("Run plan again", stale.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("6.1.5-preview.1", "6.1.5-preview.1")]
    [InlineData("6.3.5", null)]
    public async Task DependencySelectsExactPrereleaseAndNeverCrossesMinor(string request, string? resolved)
    {
        using var fixture = new Fixture();
        fixture.Design.Dependencies[0].Version = request;
        fixture.Save(fixture.Design);
        if (resolved is null)
            fixture.WriteSnapshot("Design", 7);
        var result = await fixture.Run("bundle", fixture.Library, "--product", "Design");
        Success(result);
        Assert.Equal(resolved, Assert.Single(fixture.ReadBundle("Design").Dependencies).ProductVersion);
    }

    [Fact]
    public async Task OfflineFirstReleaseSupportsLegacySingleProductSnapshot()
    {
        using var fixture = new Fixture();
        fixture.Configure(single: true);
        File.Delete(fixture.Path("repository/.agent-docs/knowledge/Design.Controls.knowledge.json"));
        File.Move(fixture.Path("repository/.agent-docs/tokens/Core/token-values.json"),
            fixture.Path("repository/.agent-docs/token-values.json"));
        var result = await fixture.Run("bundle", null);
        Success(result);
        var core = fixture.ReadBundle("Core");
        Assert.Null(core.Provenance.SinceBase);
        Assert.Equal("6.1.5", core.StandaloneControlTokens[0].Tokens[0].Since);
        Assert.Equal("3", Assert.Single(core.GlobalTokens[0].Values).Value);
    }

    [Theory]
    [InlineData("L2", "")]
    [InlineData("L3", "")]
    [InlineData("L2", "stale translation")]
    [InlineData("L3", "missing translation")]
    [InlineData("L3", "missing migration guide")]
    [InlineData("L2", "unknown API reference")]
    [InlineData("L3", "forbidden dependency")]
    [InlineData("L2", "level or examples differ")]
    [InlineData("L2", "is obsolete")]
    public async Task NarrativeRulesExamplesAndTranslationsAreMergedAtDeclaredLevel(string level, string fault)
    {
        using var fixture = new Fixture();
        fixture.Configure(coreLevel: level);
        fixture.WriteNarrative();
        if (fault == "stale translation")
            fixture.Update("repository/docs/core/i18n/zh-CN.xlf", x => x.Replace("The current summary.", "Old source."));
        if (fault == "missing translation")
            File.Delete(fixture.Path("repository/docs/core/i18n/zh-CN.xlf"));
        if (fault == "unknown API reference")
            fixture.Update("repository/docs/core/components/control.md", x => x.Replace("Control.Mode", "Control.Missing"));
        if (fault == "level or examples differ")
            fixture.Update("repository/docs/core/product/rules.en.md", x => x.Replace("Mode=\"1\"", "Mode=\"2\""));
        if (fault == "is obsolete")
        {
            fixture.Core.Components[0].Properties[0].Obsolete = new ObsoleteKnowledge { Message = "Use Size." };
            fixture.Save(fixture.Core);
        }
        if (fault == "forbidden dependency")
            fixture.Update("repository/samples/core/Examples/Usage.axaml", x => x.Replace(" />", " Tag=\"gallery:Bad\" />"));
        if (fault == "missing migration guide")
        {
            foreach (var document in new[] { "components/control.md", "components/control.en.md", "product/rules.md", "product/rules.en.md" })
                fixture.Update("repository/docs/core/" + document, x => x.Replace("Control.Mode", "Control"));
            fixture.Core.Components[0].Properties.Clear();
            fixture.Save(fixture.Core);
            fixture.Archive("Core", "6.1.4", "Core.Pkg", withProperty: true);
        }

        var result = await fixture.Run("bundle", fixture.Library, "--product", "Core");
        if (fault.Length != 0)
        {
            Assert.NotEqual(0, result.ExitCode);
            Assert.Contains(fault, result.Error, StringComparison.Ordinal);
            return;
        }

        Success(result);
        var bundle = fixture.ReadBundle("Core");
        Assert.Equal(level, bundle.Provenance.ConformanceLevel);
        var control = Assert.Single(bundle.Components);
        Assert.Equal("narrative summary", control.LocalizedSummary!.Single(t => t.Key == "en").Value);
        Assert.Equal(new[] { "cn", "en" }, control.Properties[0].LocalizedSummary!.Select(t => t.Key));
        Assert.Equal(new[] { "R-CONTROL" }, control.Narrative!.Rules);
        Assert.Equal(new[] { "P:Fixture.Control.Mode" }, control.Narrative.References);
        Assert.Equal(new[] { "setup-program", "usage" }, bundle.Examples.Select(e => e.Id));
        Assert.Equal(new[] { "axaml", "csharp" }, bundle.Examples[1].Files.Select(f => f.Language));
        Assert.DoesNotContain("example:", bundle.Examples[1].Files[0].Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EmptyCatalogAndSelectionAreDeterministic()
    {
        using var fixture = new Fixture();
        fixture.Write("empty-library/manifest.json", """{"schemaVersion":1,"products":[]}""");
        var plan = await fixture.Run("plan", fixture.Path("empty-library"), "--product", "Core", "--product-version", "6.1.5");
        Success(plan);
        using var parsed = JsonDocument.Parse(plan.Output);
        Assert.Empty(parsed.RootElement.GetProperty("readPaths").EnumerateArray());
        Assert.Equal("Core/6.1.5/", Assert.Single(parsed.RootElement.GetProperty("writeDirectories").EnumerateArray()).GetString());
        var invalid = await fixture.Run("plan", fixture.Path("empty-library"), "--product", "Core", "--product-version", "6.1.6");
        Assert.NotEqual(0, invalid.ExitCode);
        Assert.Contains("expected '6.1.6'", invalid.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void SinceNormalizesOnlyProvenExternalIdentitiesAndPreservesExplicitValue()
    {
        var baseline = Document("5.3.0", "2.0.0", "Provider", inheritedSince: "4.0.0");
        var current = Document("6.1.5", "2.1.0", "Provider");
        var localPart = current.Components[0].SemanticParts[0];
        localPart.Since = "6.0.1";
        SinceCalculator.Apply(current, baseline, new HashSet<string>(["T:Fixture.DeclaredBy"], StringComparer.Ordinal));
        Assert.Equal("5.3.0", current.Provenance.SinceBase);
        Assert.Equal("4.0.0", current.Components[0].Properties[0].Since);
        Assert.Equal("T:Fixture.DeclaredBy@2.1.0", current.Components[0].Properties[0].DeclaredBy);
        Assert.Equal("6.0.1", localPart.Since);

        var unrelated = Document("6.1.5", "2.1.0", "OtherProvider");
        SinceCalculator.Apply(unrelated, baseline, new HashSet<string>(["T:Fixture.DeclaredBy"], StringComparer.Ordinal));
        Assert.Equal("6.1.5", unrelated.Components[0].Properties[0].Since);

        static BundleDocument Document(string version, string assemblyVersion, string owner, string? inheritedSince = null) => new()
        {
            Provenance = new BundleProvenance { Version = version },
            ExternalTypes = [new() { Id = "T:Fixture.DeclaredBy", Product = owner, ProductVersion = assemblyVersion }],
            Components = [new()
            {
                Id = "T:Fixture.Control", Assembly = "Test",
                Properties = [new() { Id = "P:Fixture.DeclaredBy.Mode", DeclaredBy = "T:Fixture.DeclaredBy@" + assemblyVersion, Since = inheritedSince }],
                SemanticParts = [new() { Name = "Indicator" }]
            }]
        };
    }

    private static void Success((int ExitCode, string Output, string Error) run) =>
        Assert.True(run.ExitCode == 0, run.Output + run.Error);

    private sealed class Fixture : IDisposable
    {
        private const string TokenId = "T:Fixture.DetachedToken";
        private const string ControlId = "T:Fixture.Control";
        private readonly ExtractionFixture _processes = new();
        public string Library => Path("library");
        public string[] CatalogPaths => ["manifest.json", "Core/manifest.json", "Utilities/manifest.json", "Unrelated/manifest.json"];
        public KnowledgeDocument Core { get; } = Manifest("Core.Controls", "Core.Pkg");
        public KnowledgeDocument Helpers { get; } = Manifest("Core.Helpers", "Core.Pkg");
        public KnowledgeDocument Design { get; } = Manifest("Design.Controls", "Design.Pkg");

        public Fixture()
        {
            Configure();
            Core.Components.Add(Component(withProperty: true));
            Core.StandaloneControlTokens.Add(TokenSet());
            Core.GlobalTokens.Add(Global());
            Core.Dependencies = [new() { PackageId = "Utility.Pkg", Version = "6.1.5" }, new() { PackageId = "Missing.Pkg", Version = "1.0.0" }];
            Helpers.Dependencies.Add(new DependencyKnowledge { PackageId = "Core.Pkg", Version = "6.1.5" });
            Design.Components.Add(new ComponentKnowledge
            {
                Id = "T:Fixture.DesignControl", Name = "DesignControl", Namespace = "Fixture", Kind = "control",
                Category = "general", Summary = "Design control.", BaseTypes = [ControlId + "@6.1.5"]
            });
            Design.GlobalTokens.Add(Global());
            Design.Dependencies.Add(new DependencyKnowledge { PackageId = "Core.Pkg", Version = "6.1.5" });
            Save(Core);
            Save(Helpers);
            Save(Design);
            Save(Manifest("Ignored", null));
            WriteSnapshot("Core", 3, 4);
            WriteSnapshot("Design", 7, 9);
            Product("Core", "Core.Pkg", "7.0.0", "6.1.5-preview.1", "6.1.4", "6.0.0");
            Product("Utilities", "Utility.Pkg", "6.2.0", "6.1.3");
            Product("Unrelated", "Unrelated.Pkg", "2.0.0");
            Write("library/Core/7.0.0/llms.txt", "unrelated page");
            Write("library/manifest.json", Json(new
            {
                schemaVersion = 1,
                products = new[] { Entry("Core", "Core.Pkg", "7.0.0"), Entry("Utilities", "Utility.Pkg", "6.2.0"), Entry("Unrelated", "Unrelated.Pkg", "2.0.0") }
            }));
        }

        public void Dispose() => _processes.Dispose();
        public string Path(string relative) => System.IO.Path.Combine(_processes.Root, relative);
        public byte[] BundleBytes(string product) => File.ReadAllBytes(Path($"repository/.agent-docs/bundles/{product}/6.1.5/bundle.json"));
        public BundleDocument ReadBundle(string product) => BundleJsonReader.Read(System.Text.Encoding.UTF8.GetString(BundleBytes(product)));
        public static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
        public SortedDictionary<string, string> Files(string directory) =>
            new(Directory.EnumerateFiles(Path(directory), "*", SearchOption.AllDirectories).ToDictionary(
                file => System.IO.Path.GetRelativePath(Path(directory), file), file => Hash(File.ReadAllBytes(file))), StringComparer.Ordinal);

        public async Task<(int ExitCode, string Output, string Error)> Run(string verb, string? library, params string[] args) =>
            await _processes.RunDotnetAsync([typeof(Program).Assembly.Location, verb, Path("repository"), ..library is null ? [] : new[] { library }, ..args],
                TestContext.Current.CancellationToken);

        public void GitCheckout(string destination, IEnumerable<string> paths)
        {
            var git = Path("synthetic.git");
            var full = Path("library");
            if (!Directory.Exists(git))
            {
                ExecuteGit(null, "init", "--bare", git);
                ExecuteGit(null, $"--git-dir={git}", $"--work-tree={full}", "add", "--force", "--", ".");
            }
            var target = Directory.CreateDirectory(Path(destination)).FullName + System.IO.Path.DirectorySeparatorChar;
            ExecuteGit(string.Join('\0', paths) + "\0", $"--git-dir={git}", $"--work-tree={full}",
                "checkout-index", "--stdin", "-z", $"--prefix={target}");
        }

        private static void ExecuteGit(string? input, params string[] args)
        {
            var info = new ProcessStartInfo("git") { RedirectStandardInput = input is not null, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var arg in args)
                info.ArgumentList.Add(arg);
            using var process = Process.Start(info)!;
            if (input is not null)
            {
                process.StandardInput.Write(input);
                process.StandardInput.Close();
            }
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, error);
        }

        public void Configure(string coreLevel = "L1", bool single = false) => Write("repository/docs/agent/agent.config.json", Json(new
        {
            standard = 1, repository = "Fixture/Products", ignoredAssemblies = new[] { "Ignored" }, projects = new[] { "Fixture.slnx" },
            products = single ? new[] { Config("Core", coreLevel, "Core.Pkg", "Core.Controls", "Core.Helpers") } :
                new[] { Config("Design", "L1", "Design.Pkg", "Design.Controls"), Config("Core", coreLevel, "Core.Pkg", "Core.Controls", "Core.Helpers") }
        }));

        private static object Config(string id, string level, string package, params string[] assemblies) => new
        {
            id, level, assemblies, displayName = id, carrierPackage = package, visibility = "public",
            languages = level == "L1" ? new[] { "en" } : new[] { "en", "cn" }, defaultLanguage = level == "L1" ? "en" : "cn",
            description = new { cn = "夹具", en = "Fixture" }, narrativeRoot = "docs/" + id.ToLowerInvariant(), samples = "samples/" + id.ToLowerInvariant()
        };

        public static KnowledgeDocument Manifest(string assembly, string? package) => new()
        {
            Assembly = new AssemblyKnowledge { Name = assembly, PackageId = package, Version = "6.1.5" },
            Extractor = new ExtractorKnowledge { Name = "Fixture", Version = "1.0.0" }
        };

        public void Save(KnowledgeDocument manifest) => Write($"repository/.agent-docs/knowledge/{(manifest == Core ? "c.json" : manifest.Assembly.Name)}.knowledge.json",
            KnowledgeJsonWriter.Write(manifest));

        public void Archive(string product, string version, string package, string owner = "Fixture/Products", bool withProperty = false)
        {
            var document = new BundleDocument
            {
                Product = new BundleProduct { Id = product, DisplayName = product, Visibility = "public", DefaultLanguage = "en", Languages = ["en"] },
                Provenance = new BundleProvenance { Product = product, Version = version, Repository = owner, ConformanceLevel = "L1" },
                Assemblies = [new BundleAssembly { Name = product + ".Controls", PackageId = package }]
            };
            if (product == "Core")
            {
                var control = Component(withProperty);
                control.Assembly = "Core.Controls";
                document.Components.Add(control);
                var set = TokenSet();
                set.Assembly = "Core.Controls";
                set.Tokens[0].Since = "6.0.0";
                set.Tokens.RemoveAt(1);
                document.StandaloneControlTokens.Add(set);
            }

            var content = BundleJsonWriter.Write(document);
            var bytes = System.Text.Encoding.UTF8.GetBytes(content);
            var prefix = $"library/{product}/{version}";
            Write(prefix + "/bundle.json", content);
            Write(prefix + "/manifest.json", Json(new { schemaVersion = 1, product, version, bundle = new { path = "bundle.json", bytes = bytes.Length, sha256 = Hash(bytes) } }));
        }

        public void WriteSnapshot(string product, int global, int? control = null) => Write($"repository/.agent-docs/tokens/{product}/token-values.json",
            Json(new
            {
                contractVersion = 1, variants = new[] { new { id = "light", dimensions = new { appearance = "Light" }, featured = true } },
                globalTokens = new { Size = new { light = global.ToString(System.Globalization.CultureInfo.InvariantCulture) } },
                controlTokens = control is null ? new Dictionary<string, object>() : new() { [TokenId] = new { Size = new { light = control.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) } } }
            }));

        public void Update(string file, Func<string, string> update) => Write(file, update(File.ReadAllText(Path(file))));
        public void Write(string file, string content)
        {
            var path = Path(file);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        public void WriteNarrative()
        {
            var code = ((char)96).ToString();
            foreach (var en in new[] { false, true })
            {
                var suffix = en ? ".en.md" : ".md";
                var headers = en ? new[] { "When to use", "When not to use", "Pitfalls", "Note" } : new[] { "何时使用", "何时不用", "注意事项", "注意" };
                Write("repository/docs/core/components/control" + suffix, $"""
                    ---
                    components: [T:Fixture.Control]
                    summary: {(en ? "narrative summary" : "叙述摘要")}
                    examples: [usage]
                    ---

                    ## {headers[0]}
                    Use {code}Control.Mode{code}.

                    {code}{code}{code}
                    {code}Control.NonexistentInFence{code}
                    ## Fake heading
                    {code}{code}{code}

                    ## {headers[1]}
                    Choose a simpler control.

                    ## {headers[2]}
                    - **{headers[3]}**: Follow {code}R-CONTROL{code}.
                    """);
                Write("repository/docs/core/product/setup" + suffix, $"# Setup\n\nStart with {code}setup-program{code}.\n");
                Write("repository/docs/core/product/theming" + suffix, "# Theming\n\nChange the token values in the theme.\n");
                Write("repository/docs/core/product/rules" + suffix, en
                    ? $"## R-CONTROL\n- Level: must\n- Rule: Set {code}Control.Mode{code}.\n- Bad example: {code}<Control/>{code}\n- Good example: {code}<Control Mode=\"1\"/>{code}\n"
                    : $"## R-CONTROL\n- 等级：必须\n- 规则：设置 {code}Control.Mode{code}。\n- 反例：{code}<Control/>{code}\n- 正例：{code}<Control Mode=\"1\"/>{code}\n");
            }
            Write("repository/samples/core/Program.cs", "Console.WriteLine(\"Example\");\n");
            Write("repository/samples/core/Examples/Usage.axaml", "<UserControl xmlns=\"https://github.com/avaloniaui\"><!-- example: usage | 用法 | Usage --><Panel /></UserControl>");
            Write("repository/samples/core/Examples/Usage.axaml.cs", "// Example code-behind.\n");
            Write("repository/samples/core/Examples/Unused.axaml", "<UserControl xmlns=\"https://github.com/avaloniaui\"><!-- example: unused | 未使用 | Unused --></UserControl>");
            var translations = new XliffDocument { Culture = "zh-CN" };
            translations.SetUnit(new XliffUnit(ControlId, "A control.", "控件。"));
            translations.SetUnit(new XliffUnit("P:Fixture.Control.Mode", "The current summary.", "当前说明。"));
            Directory.CreateDirectory(Path("repository/docs/core/i18n"));
            translations.Save(Path("repository/docs/core/i18n/zh-CN.xlf"));
        }

        public static ExtensionEntryKnowledge Extension(string value) => new()
        {
            Namespace = "fixture", Fields = [new ExtensionFieldValueKnowledge { Name = "field", Type = "string", Values = [value] }]
        };

        private static ComponentKnowledge Component(bool withProperty) => new()
        {
            Id = ControlId, Name = "Control", Kind = "control", Category = "general", Namespace = "Fixture", Summary = "A control.",
            Properties = withProperty ? [new PropertyKnowledge
            {
                Id = "P:Fixture.Control.Mode", DeclaredBy = ControlId, Name = "Mode", Type = "int", Access = "readWrite",
                Kind = "clr", Summary = "The current summary."
            }] : []
        };

        private static ControlTokensKnowledge TokenSet() => new()
        {
            Id = TokenId, Tokens = [new TokenKnowledge { Name = "Size", Type = "int", Summary = "Size." }, new TokenKnowledge { Name = "Thickness", Type = "int" }]
        };

        private static GlobalTokenKnowledge Global() => new() { Name = "Size", Layer = "seed", Type = "int" };
        private static object Entry(string id, string package, string latest) => new { id, packages = new[] { package }, latest, manifest = id + "/manifest.json" };
        private static string Json(object value) => JsonSerializer.Serialize(value);
        private void Product(string product, string package, params string[] versions)
        {
            Write($"library/{product}/manifest.json", Json(new
            {
                schemaVersion = 1, product, latest = versions[0],
                versions = versions.Select(version => new { version, prerelease = version.Contains('-'), manifest = version + "/manifest.json" })
            }));
            foreach (var version in versions)
                Archive(product, version, package);
        }
    }
}
