using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Reader;
using AtomUI.Tools.LLMsGenerator.Verification;
using AtomUI.Tools.LLMsGenerator.Writers;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class LLMsWriterTests
{
    private static readonly string[] IndexHeadings =
    [
        "概述",
        "包与命名空间",
        "何时使用",
        "公共 API",
        "事件与命令",
        "使用示例",
        "状态模型",
        "主题与 Design Token",
        "AOT 与裁剪注意事项",
        "源码索引",
        "相关文档"
    ];

    private static readonly string[] SemanticHeadings =
    [
        "Semantic Parts",
        "Abstract AXAML Structure",
        "Composition Model",
        "Template Parts",
        "Pseudo Classes",
        "State Flow",
        "Theme and Token Boundaries",
        "Customization Boundaries"
    ];

    [Fact]
    public void PerControlWritersProduceContractHeadings()
    {
        var model = ReadModel("fake-control");

        var index = LLMsControlWriter.Write(model);
        var semantic = LLMsSemanticWriter.Write(model);

        model.OutputIndexPath.ShouldBe("AtomUI.Tools.Fake/controls/fake-control/index-cn.md");
        model.OutputSemanticPath.ShouldBe("AtomUI.Tools.Fake/controls/fake-control/semantic-cn.md");
        ExtractSecondLevelHeadings(index).ShouldBe(IndexHeadings);
        ExtractSecondLevelHeadings(semantic).ShouldBe(SemanticHeadings);
        index.ShouldContain(LLMsWriterConstants.GeneratedMarker);
        index.ShouldContain("### 基础用法");
        index.ShouldContain("SourceKey：`fake-basic`");
        index.ShouldContain("```axaml");
        index.ShouldContain("<atom:FakeControl Content=\"示例内容\" />");
        index.ShouldNotContain("{gallery:");
        semantic.ShouldContain(LLMsWriterConstants.GeneratedMarker);
        semantic.ShouldNotContain("<SemanticPart");
        semantic.ShouldContain("<Border Name=\"PART_Root\">");
        semantic.ShouldContain("<ContentPresenter Name=\"PART_Content\" />");
        semantic.ShouldContain("## Composition Model");
    }

    [Fact]
    public void SemanticWriterDoesNotInventAbstractStructureWhenControlThemeIsMissing()
    {
        var model = new ControlDocModel
        {
            DisplayName = "NoTemplate",
            SemanticPartsMarkdown = "| Part | AtomUI 节点 | 职责 | 相关 API | 相关 Token | 稳定性 |\n| --- | --- | --- | --- | --- | --- |\n| `root` | `NoTemplate` | root | API | Token | stable |",
            AbstractAxamlStructureMarkdown = string.Empty,
            TemplatePartsMarkdown = "无",
            PseudoClassesMarkdown = "无",
            StateSection = "state",
            ThemeSection = "theme",
            TokenSourceDescription = "token",
            CompatibilitySection = "compatibility",
            ImplementationInvariantsSection = "invariants"
        };

        var semantic = LLMsSemanticWriter.Write(model);

        semantic.ShouldNotContain("<SemanticPart");
        semantic.ShouldNotContain("<NoTemplate>");
        semantic.ShouldContain("未定位到可生成抽象 AXAML 结构的 ControlTheme 模板");
        semantic.ShouldContain("该控件主要由 public 控件和 ControlTheme 模板直接表达，没有额外运行时组合层");
    }

    [Fact]
    public void SemanticWriterIncludesThemeCompositionModelForComplexControls()
    {
        var fake = LLMsSemanticWriter.Write(ReadModel("fake-control"));
        fake.ShouldContain("## Composition Model");
        fake.ShouldContain("FakeControlBadgeAdorner");
        fake.ShouldContain("FakeControlBadgeAdornerTheme.axaml");
        fake.ShouldContain("PART_BadgeIndicator");
        fake.ShouldContain("template-stable");
        fake.ShouldContain("internal-observable");

        var composition = ExtractSecondLevelSection(fake, "Composition Model");
        composition.ShouldContain("-> FakeControlBadgeAdorner (internal adorner control theme, FakeControlBadgeAdornerTheme.axaml)");
        composition.ShouldNotContain("     -> Panel (template node)");
    }

    [Fact]
    public void RootAndAggregateWritersCoverEveryFixtureControl()
    {
        var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
        var models = FixtureRepository.ReadModels(FixtureRepository.RootPath);
        var files = LLMsDocumentationWriter.WriteAll(models, config);

        files.Count(file => file.Path.EndsWith("/index-cn.md", StringComparison.Ordinal)).ShouldBe(models.Count);
        files.Count(file => file.Path.EndsWith("/semantic-cn.md", StringComparison.Ordinal)).ShouldBe(models.Count);
        files.ShouldContain(file => file.Path == "AtomUI.Tools.Fake/llms.txt");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.Fake/llms-full-cn.txt");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.Fake/llms-semantic-cn.md");

        var index = files.Single(file => file.Path == "AtomUI.Tools.Fake/llms.txt").Content;
        index.ShouldContain("# AtomUI Tools Fake Controls LLMS");
        index.ShouldContain("- [Full CN](./llms-full-cn.txt)");
        index.ShouldContain("- [Semantic CN](./llms-semantic-cn.md)");
        index.ShouldContain("- [控件文档规范](https://github.com/AtomUI/AtomUI/blob/main/docs/engineering/contributing/control-documentation-guidelines.md)");
        index.ShouldNotContain("../engineering/");
        index.ShouldContain("./controls/fake-control/index-cn.md");
        index.ShouldContain("./controls/fake-control/semantic-cn.md");
        index.ShouldContain("./controls/plain-control/index-cn.md");
        index.ShouldNotContain("components/");

        var full = files.Single(file => file.Path == "AtomUI.Tools.Fake/llms-full-cn.txt").Content;
        full.ShouldContain("# AtomUI Tools Fake Controls Full CN");
        CountSourceMarkers(full, "index-cn.md").ShouldBe(models.Count);

        var semantic = files.Single(file => file.Path == "AtomUI.Tools.Fake/llms-semantic-cn.md").Content;
        semantic.ShouldContain("# AtomUI Tools Fake Controls Semantic CN");
        CountSourceMarkers(semantic, "semantic-cn.md").ShouldBe(models.Count);
    }

    [Fact]
    public void EnglishProjectWritersUseConfiguredLanguageSuffixes()
    {
        var config = FixtureRepository.ReadConfig(FixtureRepository.MobileRootPath);
        var models = FixtureRepository.ReadModels(FixtureRepository.MobileRootPath);
        var files = LLMsDocumentationWriter.WriteAll(models, config);

        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/controls/fake-toggle/index-en.md");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/controls/fake-toggle/semantic-en.md");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/llms.txt");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/llms-full-en.txt");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/llms-semantic-en.md");

        var index = files.Single(file => file.Path == "AtomUI.Tools.FakeMobile/llms.txt").Content;
        index.ShouldContain("# AtomUI Tools Fake Mobile LLMS");
        index.ShouldContain("## Control Docs (EN)");
        index.ShouldContain("./controls/fake-toggle/index-en.md");

        var controlIndex = files.Single(file => file.Path == "AtomUI.Tools.FakeMobile/controls/fake-toggle/index-en.md").Content;
        controlIndex.ShouldContain("- 语义结构：`./semantic-en.md`");
    }

    [Fact]
    public void WriteFilesRoundTripsThroughVerify()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
            var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(FixtureRepository.RootPath), config);

            LLMsDocumentationWriter.WriteFiles(targetRoot, files, "AtomUI.Tools.Fake");
            LLMsRepositoryIndexWriter.Write(targetRoot);

            foreach (var file in files)
            {
                File.Exists(Path.Combine(targetRoot, file.Path)).ShouldBeTrue();
            }

            LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, "AtomUI.Tools.Fake", []).ShouldBeEmpty();
            LLMsVerifier.VerifyRepositoryIndex(targetRoot).ShouldBeEmpty();
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void WriteFilesPrunesStaleFilesOnlyInsideProjectDirectory()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
            var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(FixtureRepository.RootPath), config);

            var stalePath = Path.Combine(targetRoot, "AtomUI.Tools.Fake/controls/stale/index-cn.md");
            Directory.CreateDirectory(Path.GetDirectoryName(stalePath)!);
            File.WriteAllText(stalePath, "stale");
            var otherProjectFile = Path.Combine(targetRoot, "AtomUI.Tools.FakeMobile/llms.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(otherProjectFile)!);
            File.WriteAllText(otherProjectFile, "hand written");

            LLMsDocumentationWriter.WriteFiles(targetRoot, files, "AtomUI.Tools.Fake");

            File.Exists(stalePath).ShouldBeFalse();
            File.Exists(otherProjectFile).ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void RepositoryIndexAggregatesProjectsAndSurvivesIncrementalGeneration()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            GenerateInto(FixtureRepository.MobileRootPath, targetRoot);
            GenerateInto(FixtureRepository.RootPath, targetRoot);

            var repositoryIndex = File.ReadAllText(Path.Combine(targetRoot, "llms.txt"));
            repositoryIndex.ShouldContain("./AtomUI.Tools.Fake/llms.txt");
            repositoryIndex.ShouldContain("./AtomUI.Tools.FakeMobile/llms.txt");

            GenerateInto(FixtureRepository.MobileRootPath, targetRoot);

            File.ReadAllText(Path.Combine(targetRoot, "llms.txt"))
                .ShouldContain("./AtomUI.Tools.Fake/llms.txt");
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void PruneAndVerifyShareTheGeneratedPathBoundary()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
            var projectId = ControlInventory.SanitizeProjectId(config.ProjectId);
            var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(FixtureRepository.RootPath), config);

            LLMsDocumentationWriter.WriteFiles(targetRoot, files, projectId);
            LLMsRepositoryIndexWriter.Write(targetRoot);

            var foreignPath = Path.Combine(targetRoot, "AtomUI.Tools.Fake/controls/fake-control/foreign-index-cn.md");
            File.WriteAllText(foreignPath, "foreign");

            LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, projectId, [])
                        .ShouldContain(diagnostic => diagnostic.Contains("foreign-index-cn.md", StringComparison.Ordinal));

            LLMsDocumentationWriter.WriteFiles(targetRoot, files, projectId);

            File.Exists(foreignPath).ShouldBeFalse();
            LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, projectId, []).ShouldBeEmpty();
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    private static void GenerateInto(string sourceRoot, string targetRoot)
    {
        var config = FixtureRepository.ReadConfig(sourceRoot);
        var projectId = ControlInventory.SanitizeProjectId(config.ProjectId);
        var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(sourceRoot), config);
        LLMsDocumentationWriter.WriteFiles(targetRoot, files, projectId);
        LLMsRepositoryIndexWriter.Write(targetRoot);
    }

    private static ControlDocModel ReadModel(string controlName)
    {
        return FixtureRepository.ReadModels(FixtureRepository.RootPath)
                                .Single(model => model.ControlName == controlName);
    }

    private static string[] ExtractSecondLevelHeadings(string markdown)
    {
        return markdown.Split('\n')
                       .Where(line => line.StartsWith("## ", StringComparison.Ordinal))
                       .Select(line => line[3..].Trim())
                       .ToArray();
    }

    private static string ExtractSecondLevelSection(string markdown, string heading)
    {
        var lines = markdown.ReplaceLineEndings("\n").Split('\n');
        var start = Array.FindIndex(lines, line => line == $"## {heading}");
        if (start < 0)
        {
            return string.Empty;
        }

        var end = Array.FindIndex(lines, start + 1, line => line.StartsWith("## ", StringComparison.Ordinal));
        if (end < 0)
        {
            end = lines.Length;
        }

        return string.Join('\n', lines[start..end]);
    }

    private static int CountSourceMarkers(string content, string fileName)
    {
        return content.Split('\n').Count(line =>
            line.StartsWith("Source: ./controls/", StringComparison.Ordinal) &&
            line.EndsWith(fileName, StringComparison.Ordinal));
    }
}
