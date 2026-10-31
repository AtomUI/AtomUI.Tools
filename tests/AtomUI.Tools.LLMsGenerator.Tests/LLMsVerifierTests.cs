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
            Language = "cn",
            OutputIndexPath = "AtomUI.Tools.Fake/controls/broken/index-cn.md",
            OutputSemanticPath = "AtomUI.Tools.Fake/controls/broken/semantic-cn.md"
        };

        var diagnostics = LLMsVerifier.ValidateSource(model);

        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("metadata", StringComparison.Ordinal));
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("export source table", StringComparison.Ordinal));
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("semantic parts", StringComparison.OrdinalIgnoreCase));
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("token.md", StringComparison.Ordinal));
    }

    [Fact]
    public void SourceVerifierRejectsWrongOutputPathShape()
    {
        var model = new ControlDocModel
        {
            ControlName = "broken",
            ProjectId = "AtomUI.Tools.Fake",
            Language = "cn",
            HasExplicitMetadata = true,
            HasExplicitExportSourceTable = true,
            HasExplicitSemanticParts = true,
            HasTokenDoc = true,
            OutputIndexPath = "docs/AI/generated/llms/controls/broken/index-cn.md",
            OutputSemanticPath = "AtomUI.Tools.Fake/controls/broken/semantic-cn.md"
        };

        var diagnostics = LLMsVerifier.ValidateSource(model);

        diagnostics.Count.ShouldBe(1);
        diagnostics.ShouldContain(diagnostic => diagnostic.Contains("generated output path", StringComparison.Ordinal));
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
            "AtomUI.Tools.Fake/controls/broken/index-cn.md", content, []);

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
            "AtomUI.Tools.Fake/controls/broken/index-cn.md",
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
                "AtomUI.Tools.Fake/llms.txt",
                "# Index\n\n" + LLMsWriterConstants.GeneratedMarker + "\n");
            var stalePath = Path.Combine(directory.FullName, "AtomUI.Tools.Fake/controls/stale/index-cn.md");
            Directory.CreateDirectory(Path.GetDirectoryName(stalePath)!);
            File.WriteAllText(stalePath, "stale");

            var diagnostics = LLMsVerifier.VerifyGeneratedFiles(directory.FullName, [expected], "AtomUI.Tools.Fake", []);

            diagnostics.ShouldContain(diagnostic => diagnostic.Contains("stale generated file", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }

    [Fact]
    public void RepositoryIndexVerifierReportsMissingAndStaleIndex()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            LLMsVerifier.VerifyRepositoryIndex(targetRoot)
                        .ShouldContain(diagnostic => diagnostic.Contains("repository index is missing", StringComparison.Ordinal));

            var indexPath = Path.Combine(targetRoot, LLMsRepositoryIndexWriter.RepositoryIndexFileName);
            File.WriteAllText(indexPath, "# Edited by hand\n");
            LLMsVerifier.VerifyRepositoryIndex(targetRoot)
                        .ShouldContain(diagnostic => diagnostic.Contains("repository index is stale", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    private static string ForbiddenExternalName()
    {
        return "Ant" + " " + "Design";
    }
}
