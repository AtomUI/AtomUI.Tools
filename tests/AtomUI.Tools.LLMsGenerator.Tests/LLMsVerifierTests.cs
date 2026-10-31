using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Reader;
using AtomUI.Tools.LLMsGenerator.Verification;
using AtomUI.Tools.LLMsGenerator.Writers;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class LLMsVerifierTests
{
    [Fact]
    public void SourceVerifierAcceptsFixtureDocs()
    {
        var models = FixtureRepository.ReadModels(FixtureRepository.RootPath)
                                      .Concat(FixtureRepository.ReadModels(FixtureRepository.MobileRootPath))
                                      .ToArray();

        models.ShouldAllBe(model => LLMsVerifier.ValidateSource(model).Count == 0);
    }

    [Fact]
    public void SourceVerifierReportsIncompleteDocModel()
    {
        var model = new ControlDocModel
        {
            ControlName = "broken",
            ProjectId = "AtomUI.Tools.Fake",
            Version = FixtureRepository.Version,
            Language = "cn",
            OutputIndexPath = "AtomUI.Tools.Fake/1.0.0/controls/broken/index-cn.md",
            OutputSemanticPath = "AtomUI.Tools.Fake/1.0.0/controls/broken/semantic-cn.md"
        };

        var diagnostics = LLMsVerifier.ValidateSource(model);

        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("metadata", StringComparison.Ordinal));
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("export source table", StringComparison.Ordinal));
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("semantic parts", StringComparison.OrdinalIgnoreCase));
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("token.md", StringComparison.Ordinal));
    }

    [Fact]
    public void SourceVerifierRejectsMissingOrInvalidSummary()
    {
        Diagnose(string.Empty).ShouldContain(d => d.Contains("lacks summary (摘要)", StringComparison.Ordinal));
        Diagnose(new string('字', 81)).ShouldContain(d => d.Contains("summary exceeds 80 characters", StringComparison.Ordinal));
        Diagnose("见 [Button](./button.md)").ShouldContain(d => d.Contains("summary must be a single line without links", StringComparison.Ordinal));
        Diagnose("第一行\n第二行").ShouldContain(d => d.Contains("summary must be a single line without links", StringComparison.Ordinal));
        Diagnose(new string('字', 80)).ShouldNotContain(d => d.Contains("summary", StringComparison.Ordinal));

        static IReadOnlyList<string> Diagnose(string summary)
        {
            var model = new ControlDocModel
            {
                ControlName = "broken",
                ProjectId = "AtomUI.Tools.Fake",
                Version = FixtureRepository.Version,
                Language = "cn",
                Summary = summary,
                HasExplicitMetadata = true,
                HasExplicitExportSourceTable = true,
                HasExplicitSemanticParts = true,
                HasTokenDoc = true,
                OutputIndexPath = "AtomUI.Tools.Fake/1.0.0/controls/broken/index-cn.md",
                OutputSemanticPath = "AtomUI.Tools.Fake/1.0.0/controls/broken/semantic-cn.md"
            };
            return LLMsVerifier.ValidateSource(model);
        }
    }

    [Fact]
    public void SourceVerifierRejectsWrongOutputPathShape()
    {
        var model = new ControlDocModel
        {
            ControlName = "broken",
            ProjectId = "AtomUI.Tools.Fake",
            Version = FixtureRepository.Version,
            Language = "cn",
            Summary = "合成摘要。",
            HasExplicitMetadata = true,
            HasExplicitExportSourceTable = true,
            HasExplicitSemanticParts = true,
            HasTokenDoc = true,
            OutputIndexPath = "docs/AI/generated/llms/controls/broken/index-cn.md",
            OutputSemanticPath = "AtomUI.Tools.Fake/1.0.0/controls/broken/semantic-cn.md"
        };

        var diagnostics = LLMsVerifier.ValidateSource(model);

        diagnostics.Count.ShouldBe(1);
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains(
            "generated output path is not <product>/<version>/controls/<control>/index-<lang>.md.",
            StringComparison.Ordinal));
    }

    [Fact]
    public void GeneratedContentVerifierAppliesStructuralRulesWithoutConfiguredPatterns()
    {
        var content = $"""
        # Broken

        Generated output contains components/button/index-cn.md.
        TODO: fill this in.
        {ForbiddenExternalName()}
        """;

        var diagnostics = LLMsVerifier.ValidateGeneratedContent(
            "AtomUI.Tools.Fake/1.0.0/controls/broken/index-cn.md", content, []);

        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("generated marker", StringComparison.OrdinalIgnoreCase));
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("placeholder", StringComparison.OrdinalIgnoreCase));
        diagnostics.ShouldNotContain(diagnostic => diagnostic.Contains("forbidden pattern", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GeneratedContentVerifierFlagsConfiguredForbiddenPatterns()
    {
        var content = $"""
        # Broken

        Generated output contains components/button/index-cn.md.
        {ForbiddenExternalName()}
        """;

        var diagnostics = LLMsVerifier.ValidateGeneratedContent(
            "AtomUI.Tools.Fake/1.0.0/controls/broken/index-cn.md",
            content,
            FixtureRepository.CompileForbiddenPatterns(FixtureRepository.RootPath));

        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("forbidden pattern matched (旧组件路径)", StringComparison.Ordinal));
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("forbidden pattern matched (外部项目名)", StringComparison.Ordinal));
    }

    [Fact]
    public void GeneratedOutputVerifierRejectsStaleFilesOnDisk()
    {
        var directory = Directory.CreateTempSubdirectory("atomui-tools-llms-verify-");
        try
        {
            var expected = new GeneratedLLMsFile(
                "AtomUI.Tools.Fake/1.0.0/llms.txt",
                "# Index\n\n" + "> " + LLMsLanguages.Get("cn").GeneratedMarker + "\n");
            var stalePath = Path.Combine(directory.FullName, "AtomUI.Tools.Fake/1.0.0/controls/stale/index-cn.md");
            Directory.CreateDirectory(Path.GetDirectoryName(stalePath)!);
            File.WriteAllText(stalePath, "stale");
            var otherVersionPath = Path.Combine(directory.FullName, "AtomUI.Tools.Fake/0.9.0/controls/old/index-cn.md");
            Directory.CreateDirectory(Path.GetDirectoryName(otherVersionPath)!);
            File.WriteAllText(otherVersionPath, "other version");

            var diagnostics = LLMsVerifier.VerifyGeneratedFiles(directory.FullName, [expected], "AtomUI.Tools.Fake/1.0.0", []);

            diagnostics.ShouldContain(diagnostic => diagnostic.Contains("stale generated file", StringComparison.OrdinalIgnoreCase));
            diagnostics.ShouldNotContain(diagnostic => diagnostic.Contains("0.9.0", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }

    [Fact]
    public void LibraryIndexVerifierReportsProductWithoutVersions()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            LLMsVerifier.VerifyLibraryIndexes(targetRoot, "AtomUI.Tools.Fake")
                        .ShouldContain(diagnostic => diagnostic.StartsWith("AtomUI.Tools.Fake/llms.txt is missing", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void StructureRejectsNonStandardIndexes()
    {
        LLMsTxtStructure.Validate("x", "# T\n\n> s\n\n## A\n\n### B\n").ShouldContain(d => d.Contains("H3", StringComparison.Ordinal));
        LLMsTxtStructure.Validate("x", "intro\n# T\n").ShouldContain(d => d.Contains("first line", StringComparison.Ordinal));
        LLMsTxtStructure.Validate("x", "# T\n\nno quote\n").ShouldContain(d => d.Contains("blockquote", StringComparison.Ordinal));
        LLMsTxtStructure.Validate("x", "# T\n\n> s\n\n## A\n\nplain text\n").ShouldContain(d => d.Contains("link list", StringComparison.Ordinal));
        LLMsTxtStructure.Validate("x", "# T\n\n> s\n\n## Optional\n\n- [a](./a)\n\n## B\n\n- [b](./b)\n").ShouldContain(d => d.Contains("Optional", StringComparison.Ordinal));
        LLMsTxtStructure.Validate("x", "# T\n\n> s\n\np\n\n## A\n\n- [List\\[T\\]](./a): n\n").ShouldBeEmpty();
        LLMsTxtStructure.Validate("x", "# T\n\n> s\n\n# U\n").ShouldContain(d => d.Contains("only one H1", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryGeneratedLlmsTxtPassesStructureAndLinkChecks()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(FixtureRepository.RootPath, root, "1.0.0");
            Generate(FixtureRepository.RootPath, root, "1.1.0");
            Generate(FixtureRepository.MobileRootPath, root, "1.0.0");
            var indexes = Directory.GetFiles(root, "llms*.txt", SearchOption.AllDirectories)
                                   .Where(p => !p.Contains("llms-full-", StringComparison.Ordinal) &&
                                               !p.Contains("llms-small-", StringComparison.Ordinal))
                                   .ToArray();
            indexes.ShouldNotBeEmpty();
            foreach (var path in indexes)
            {
                LLMsTxtStructure.Validate(path, File.ReadAllText(path)).ShouldBeEmpty();
            }

            LLMsVerifier.VerifyLinks(root, "AtomUI.Tools.Fake").ShouldBeEmpty();
            LLMsVerifier.VerifyLinks(root, "AtomUI.Tools.FakeMobile").ShouldBeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LinkCheckReportsMissingTarget()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(FixtureRepository.RootPath, root, "1.0.0");
            File.Delete(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/semantic-cn.md"));
            LLMsVerifier.VerifyLinks(root, "AtomUI.Tools.Fake").ShouldContain(d => d.Contains("broken link ./controls/fake-control/semantic-cn.md", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LinkCheckIgnoresEmbeddedDocContentInAggregates()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(FixtureRepository.RootPath, root, "1.0.0");
            File.AppendAllText(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/llms-full-cn.txt"), "handlers[0](sender)\n[x](./nowhere.md)\n");
            LLMsVerifier.VerifyLinks(root, "AtomUI.Tools.Fake").ShouldBeEmpty();
            File.AppendAllText(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/llms.txt"), "- [y](./nowhere.md)\n");
            LLMsVerifier.VerifyLinks(root, "AtomUI.Tools.Fake").ShouldContain(d => d.Contains("broken link ./nowhere.md", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LinkCheckRejectsLinksLeavingVersionDirectory()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(FixtureRepository.RootPath, root, "1.0.0");
            File.AppendAllText(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/llms.txt"), "- [x](../llms.txt)\n");
            LLMsVerifier.VerifyLinks(root, "AtomUI.Tools.Fake").ShouldContain(d => d.Contains("link leaves version directory ../llms.txt", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ManifestIntegrityReportsTampering()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(FixtureRepository.RootPath, root, "1.0.0");
            File.AppendAllText(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/llms-small-cn.txt"), "x\n");
            var diagnostics = LLMsVerifier.VerifyManifestIntegrity(root, "AtomUI.Tools.Fake");
            diagnostics.ShouldContain(d => d.Contains("manifest mismatch (sha256)", StringComparison.Ordinal));
            diagnostics.ShouldContain(d => d.Contains("manifest mismatch (bytes)", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ManifestIntegrityIgnoresLineEndings()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(FixtureRepository.RootPath, root, "1.0.0");
            var path = Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md");
            File.WriteAllText(path, File.ReadAllText(path).ReplaceLineEndings("\r\n"));
            LLMsVerifier.VerifyManifestIntegrity(root, "AtomUI.Tools.Fake").ShouldBeEmpty();
            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0"]).ShouldBe(0);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void VerifyAcceptsCrlfCheckoutOfWholeLibrary()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(FixtureRepository.RootPath, root, "1.0.0");
            Generate(FixtureRepository.MobileRootPath, root, "2.0.0");
            var converted = 0;
            foreach (var path in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                if (path.EndsWith(".txt", StringComparison.Ordinal) ||
                    path.EndsWith(".md", StringComparison.Ordinal) ||
                    path.EndsWith(".json", StringComparison.Ordinal))
                {
                    File.WriteAllText(path, File.ReadAllText(path).ReplaceLineEndings("\r\n"));
                    converted++;
                }
            }

            converted.ShouldBeGreaterThan(0);
            File.ReadAllText(Path.Combine(root, "llms.txt")).ShouldContain("\r\n");
            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0"]).ShouldBe(0);
            Program.Main(["verify", FixtureRepository.MobileRootPath, root, "--product-version", "2.0.0"]).ShouldBe(0);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LinkCheckIgnoresNonGeneratedIndexes()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(FixtureRepository.RootPath, root, "1.0.0");
            Generate(FixtureRepository.MobileRootPath, root, "2.0.0");
            const string deadLink = "# Notes\n\n> stray\n\n- [dead](./nowhere.md)\n";
            File.WriteAllText(Path.Combine(root, "README.md"), deadLink);
            Directory.CreateDirectory(Path.Combine(root, "notes"));
            File.WriteAllText(Path.Combine(root, "notes/llms.txt"), deadLink);
            Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/draft"));
            File.WriteAllText(Path.Combine(root, "AtomUI.Tools.Fake/draft/llms.txt"), deadLink);
            Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/9.9.9"));
            File.WriteAllText(Path.Combine(root, "AtomUI.Tools.Fake/9.9.9/llms.txt"), deadLink);

            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0"]).ShouldBe(0);
            Program.Main(["verify", FixtureRepository.MobileRootPath, root, "--product-version", "2.0.0"]).ShouldBe(0);
            Generate(FixtureRepository.RootPath, root, "1.1.0");
            Generate(FixtureRepository.MobileRootPath, root, "2.1.0");
            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.1.0"]).ShouldBe(0);
            Program.Main(["verify", FixtureRepository.MobileRootPath, root, "--product-version", "2.1.0"]).ShouldBe(0);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void Generate(string sourceRoot, string root, string version)
    {
        Program.Main(["generate", sourceRoot, root, "--product-version", version]).ShouldBe(0);
    }

    private static string ForbiddenExternalName()
    {
        return "Ant" + " " + "Design";
    }
}
