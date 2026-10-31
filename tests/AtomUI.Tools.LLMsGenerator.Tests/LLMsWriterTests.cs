using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Markdown;
using AtomUI.Tools.LLMsGenerator.Reader;
using AtomUI.Tools.LLMsGenerator.Verification;
using AtomUI.Tools.LLMsGenerator.Versioning;
using AtomUI.Tools.LLMsGenerator.Writers;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class LLMsWriterTests
{
    private const string FakeVersionRoot = "AtomUI.Tools.Fake/1.0.0";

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

        model.OutputIndexPath.ShouldBe("AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md");
        model.OutputSemanticPath.ShouldBe("AtomUI.Tools.Fake/1.0.0/controls/fake-control/semantic-cn.md");
        ExtractSecondLevelHeadings(index).ShouldBe(IndexHeadings);
        ExtractSecondLevelHeadings(semantic).ShouldBe(SemanticHeadings);
        index.ShouldContain("> " + LLMsLanguages.Get("cn").GeneratedMarker);
        index.ShouldNotContain("| 摘要 |");
        index.ShouldContain("### 基础用法");
        index.ShouldContain("SourceKey：`fake-basic`");
        index.ShouldContain("```axaml");
        index.ShouldContain("<atom:FakeControl Content=\"示例内容\" />");
        index.ShouldNotContain("{gallery:");
        semantic.ShouldContain("> " + LLMsLanguages.Get("cn").GeneratedMarker);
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
            Language = "cn",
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
    public void VersionIndexFollowsLlmsTxtStandard()
    {
        var content = WriteFixtureIndex();
        content.ShouldStartWith("# AtomUI Tools Fake Controls 1.0.0\n\n> AtomUI Tools 合成测试产品。\n\n生成产物：");
        content.ShouldNotContain("\n### ");
        content.ShouldNotContain("## Source Docs");
        content.ShouldContain("\n## Docs\n\n- [全量文档](./llms-full-cn.txt): 全部控件的完整文档\n- [精简文档](./llms-small-cn.txt): 每个控件的概述、包与命名空间、何时使用与公共 API\n");
        content.ShouldContain("\n## 通用\n\n- [FakeControl](./controls/fake-control/index-cn.md): 触发动作并展示状态的合成控件。\n");
        var optional = content.IndexOf("\n## Optional\n", StringComparison.Ordinal);
        optional.ShouldBeGreaterThan(0);
        content.IndexOf("\n## ", optional + 1, StringComparison.Ordinal).ShouldBe(-1);
        content[optional..].ShouldContain("- [FakeControl 语义结构](./controls/fake-control/semantic-cn.md): Semantic Parts、模板部件、伪类与主题边界");
        content[optional..].ShouldContain("- [语义聚合](./llms-semantic-cn.md): 全部控件的语义结构");
        content[optional..].ShouldContain("- [控件文档规范](https://github.com/");
        content.ShouldNotContain("其他语言");
    }

    [Fact]
    public void LinkTextEscapesBrackets()
    {
        GeneratedMarkdown.EscapeLinkText("List[T]").ShouldBe(@"List\[T\]");
    }

    [Fact]
    public void SmallAggregateKeepsOnlyCoreSections()
    {
        var small = FileContent(LLMsAggregateKind.Small);
        small.ShouldContain("Source: ./controls/fake-control/index-cn.md");
        small.ShouldContain("## 公共 API");
        small.ShouldNotContain("## 源码索引");
        small.ShouldNotContain("## 使用示例");
        small.ShouldContain("> 触发动作并展示状态的合成控件。");
    }

    [Fact]
    public void SplitH2IgnoresHeadingsInsideCodeBlocks()
    {
        GeneratedMarkdown.SplitH2("# T\n\n## A\n\n```md\n## not\n```\n\n## B\n\nb\n")
                         .Select(s => s.Title).ShouldBe(["A", "B"]);
    }

    [Fact]
    public void SplitH2KeepsDeeperHeadingsInsideTheirSection()
    {
        var sections = GeneratedMarkdown.SplitH2("# T\n\nintro\n\n## A\n\na\n\n### A1\n\na1\n\n## B\n\nb\n");
        sections.Select(s => s.Title).ShouldBe(["A", "B"]);
        sections[0].Content.ShouldBe("a\n\n### A1\n\na1");
        sections[1].Content.ShouldBe("b");
    }

    [Fact]
    public void AggregatesStartWithVersionedHeaderAndBlockquoteMarker()
    {
        var full = FileContent(LLMsAggregateKind.Full);
        full.ShouldStartWith("# AtomUI Tools Fake Controls 1.0.0\n\n> AtomUI Tools 合成测试产品。\n\n> 生成产物：");
        full.ShouldEndWith("\n");
        full.ShouldNotEndWith("\n\n");
    }

    [Fact]
    public void RootAndAggregateWritersCoverEveryFixtureControl()
    {
        var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
        var models = FixtureRepository.ReadModels(FixtureRepository.RootPath);
        var files = LLMsDocumentationWriter.WriteAll(models, config, Build());

        files.Count(file => file.Path.EndsWith("/index-cn.md", StringComparison.Ordinal)).ShouldBe(models.Count);
        files.Count(file => file.Path.EndsWith("/semantic-cn.md", StringComparison.Ordinal)).ShouldBe(models.Count);
        files.Skip(models.Count * 2).Select(file => file.Path).ShouldBe(
        [
            "AtomUI.Tools.Fake/1.0.0/llms.txt",
            "AtomUI.Tools.Fake/1.0.0/llms-full-cn.txt",
            "AtomUI.Tools.Fake/1.0.0/llms-small-cn.txt",
            "AtomUI.Tools.Fake/1.0.0/llms-semantic-cn.md",
            "AtomUI.Tools.Fake/1.0.0/manifest.json"
        ]);

        var index = files.Single(file => file.Path == "AtomUI.Tools.Fake/1.0.0/llms.txt").Content;
        index.ShouldStartWith("# AtomUI Tools Fake Controls 1.0.0\n");
        index.ShouldContain("- [控件文档规范](https://github.com/AtomUI/AtomUI/blob/main/docs/engineering/contributing/control-documentation-guidelines.md)\n");
        index.ShouldNotContain("../engineering/");
        index.ShouldContain("./controls/fake-control/index-cn.md");
        index.ShouldContain("./controls/fake-control/semantic-cn.md");
        index.ShouldContain("./controls/plain-control/index-cn.md");
        index.ShouldContain("./controls/plain-control/semantic-cn.md");
        index.ShouldNotContain("components/");
        index.ShouldNotContain("> 生成产物：");

        var full = files.Single(file => file.Path == "AtomUI.Tools.Fake/1.0.0/llms-full-cn.txt").Content;
        full.ShouldStartWith("# AtomUI Tools Fake Controls 1.0.0\n");
        CountSourceMarkers(full, "index-cn.md").ShouldBe(models.Count);
        full.ShouldContain("## 源码索引");

        var small = files.Single(file => file.Path == "AtomUI.Tools.Fake/1.0.0/llms-small-cn.txt").Content;
        CountSourceMarkers(small, "index-cn.md").ShouldBe(models.Count);
        ExtractSecondLevelHeadings(small).Distinct().ShouldBe(["概述", "包与命名空间", "何时使用", "公共 API"]);

        var semantic = files.Single(file => file.Path == "AtomUI.Tools.Fake/1.0.0/llms-semantic-cn.md").Content;
        semantic.ShouldStartWith("# AtomUI Tools Fake Controls 1.0.0\n");
        CountSourceMarkers(semantic, "semantic-cn.md").ShouldBe(models.Count);
    }

    [Fact]
    public void EnglishProjectWritersUseConfiguredLanguageSuffixes()
    {
        var config = FixtureRepository.ReadConfig(FixtureRepository.MobileRootPath);
        var models = FixtureRepository.ReadModels(FixtureRepository.MobileRootPath);
        var files = LLMsDocumentationWriter.WriteAll(models, config, Build());

        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/1.0.0/controls/fake-toggle/index-en.md");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/1.0.0/controls/fake-toggle/semantic-en.md");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/1.0.0/llms.txt");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/1.0.0/llms-full-en.txt");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/1.0.0/llms-small-en.txt");
        files.ShouldContain(file => file.Path == "AtomUI.Tools.FakeMobile/1.0.0/llms-semantic-en.md");

        var index = files.Single(file => file.Path == "AtomUI.Tools.FakeMobile/1.0.0/llms.txt").Content;
        index.ShouldStartWith("# AtomUI Tools Fake Mobile 1.0.0\n\n> AtomUI Tools synthetic mobile product.\n\nGenerated file:");
        index.ShouldContain("\n## Docs\n");
        index.ShouldContain("\n## General\n\n- [");
        index.ShouldContain("](./controls/fake-toggle/index-en.md): ");
        index.ShouldContain("](./controls/fake-toggle/semantic-en.md): ");
        index.ShouldContain("](./llms-full-en.txt): ");
        index.ShouldContain("](./llms-small-en.txt): ");
        index.ShouldContain("](./llms-semantic-en.md): ");
        index.ShouldNotContain("## Optional\n\n- [控件");

        var small = files.Single(file => file.Path == "AtomUI.Tools.FakeMobile/1.0.0/llms-small-en.txt").Content;
        small.ShouldContain("Source: ./controls/fake-toggle/index-en.md");
        small.ShouldContain("## Public API");
        small.ShouldNotContain("## Source Index");

        var controlIndex = files.Single(file => file.Path == "AtomUI.Tools.FakeMobile/1.0.0/controls/fake-toggle/index-en.md").Content;
        controlIndex.ShouldContain("- Semantic structure: `./semantic-en.md`");
    }

    [Fact]
    public void EnglishProjectWritersUseEnglishHeadingsAndMarker()
    {
        var model = FixtureRepository.ReadModels(FixtureRepository.MobileRootPath).Single();
        var index = LLMsControlWriter.Write(model);

        index.ShouldContain("\n## Overview\n");
        index.ShouldContain("\n## Package and Namespaces\n");
        index.ShouldNotContain("## 概述");
        index.ShouldContain("> Generated file:");
        LLMsSemanticWriter.Write(model).ShouldStartWith($"# {model.DisplayName} Semantic Structure\n");
    }

    [Fact]
    public void WriteVersionRoundTripsThroughVerify()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
            var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(FixtureRepository.RootPath), config, Build());

            LLMsDocumentationWriter.WriteVersion(targetRoot, FakeVersionRoot, files, force: false);
            WriteLibraryIndexes(targetRoot, "AtomUI.Tools.Fake");

            foreach (var file in files)
            {
                File.Exists(Path.Combine(targetRoot, file.Path)).ShouldBeTrue();
            }

            LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, FakeVersionRoot, []).ShouldBeEmpty();
            LLMsVerifier.VerifyLibraryIndexes(targetRoot, "AtomUI.Tools.Fake").ShouldBeEmpty();
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void WriteVersionPrunesStaleFilesOnlyInsideVersionDirectory()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
            var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(FixtureRepository.RootPath), config, Build());

            var stalePath = Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/controls/stale/index-cn.md");
            Directory.CreateDirectory(Path.GetDirectoryName(stalePath)!);
            File.WriteAllText(stalePath, "stale");
            var staleSmall = Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/llms-small-en.txt");
            File.WriteAllText(staleSmall, "stale");
            var handWritten = Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/README.md");
            File.WriteAllText(handWritten, "hand written");
            var otherVersionFile = Path.Combine(targetRoot, "AtomUI.Tools.Fake/0.9.0/controls/old/index-cn.md");
            Directory.CreateDirectory(Path.GetDirectoryName(otherVersionFile)!);
            File.WriteAllText(otherVersionFile, "other version");
            var otherProjectFile = Path.Combine(targetRoot, "AtomUI.Tools.FakeMobile/llms.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(otherProjectFile)!);
            File.WriteAllText(otherProjectFile, "hand written");

            LLMsDocumentationWriter.WriteVersion(targetRoot, FakeVersionRoot, files, force: true);

            File.Exists(stalePath).ShouldBeFalse();
            Directory.Exists(Path.GetDirectoryName(stalePath)!).ShouldBeFalse();
            File.Exists(staleSmall).ShouldBeFalse();
            File.Exists(handWritten).ShouldBeTrue();
            File.Exists(otherVersionFile).ShouldBeTrue();
            File.Exists(otherProjectFile).ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void WriteVersionRefusesExistingDirectoryAndFilesOutsideVersionRoot()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Directory.CreateDirectory(Path.Combine(targetRoot, FakeVersionRoot));
            var file = new GeneratedLLMsFile($"{FakeVersionRoot}/llms.txt", "# x\n");

            Should.Throw<InvalidOperationException>(() =>
                    LLMsDocumentationWriter.WriteVersion(targetRoot, FakeVersionRoot, [file], force: false))
                  .Message.ShouldBe($"Version 1.0.0 already published: {FakeVersionRoot}");

            Should.Throw<InvalidOperationException>(() =>
                LLMsDocumentationWriter.WriteVersion(
                    targetRoot,
                    "AtomUI.Tools.Fake/1.0.1",
                    [new GeneratedLLMsFile("AtomUI.Tools.Fake/llms.txt", "# x\n")],
                    force: false));
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/llms.txt")).ShouldBeFalse();
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void RegeneratingOneVersionNeverTouchesAnother()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, "1.0.0").ShouldBe(0);
            Generate(root, "1.0.1").ShouldBe(0);
            var before = SnapshotBytes(root, "AtomUI.Tools.Fake/1.0.0");
            before.ShouldNotBeEmpty();

            Generate(root, "1.0.1", "--force").ShouldBe(0);

            var after = SnapshotBytes(root, "AtomUI.Tools.Fake/1.0.0");
            after.Keys.ShouldBe(before.Keys);
            foreach (var (path, bytes) in before)
            {
                after[path].ShouldBe(bytes, path);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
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
            var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(FixtureRepository.RootPath), config, Build());

            var versionRoot = LLMsPaths.VersionRoot(projectId, FixtureRepository.Version);
            LLMsDocumentationWriter.WriteVersion(targetRoot, versionRoot, files, force: false);
            WriteLibraryIndexes(targetRoot, projectId);

            var foreignPath = Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/foreign-index-cn.md");
            File.WriteAllText(foreignPath, "foreign");

            LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, versionRoot, [])
                        .ShouldContain(diagnostic => diagnostic.Contains("foreign-index-cn.md", StringComparison.Ordinal));

            LLMsDocumentationWriter.WriteVersion(targetRoot, versionRoot, files, force: true);

            File.Exists(foreignPath).ShouldBeFalse();
            LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, versionRoot, []).ShouldBeEmpty();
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
        var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(sourceRoot), config, Build());
        LLMsDocumentationWriter.WriteVersion(
            targetRoot,
            LLMsPaths.VersionRoot(projectId, FixtureRepository.Version),
            files,
            force: true);
        WriteLibraryIndexes(targetRoot, projectId);
    }

    private static void WriteLibraryIndexes(string targetRoot, string productId)
    {
        LLMsLibraryIndexWriter.Write(targetRoot, LLMsLibraryIndexWriter.BuildProductFiles(targetRoot, productId));
        LLMsLibraryIndexWriter.Write(targetRoot, LLMsLibraryIndexWriter.BuildRootFiles(targetRoot));
    }

    private static string WriteFixtureIndex()
    {
        var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
        var models = FixtureRepository.ReadModels(FixtureRepository.RootPath);
        return LLMsIndexWriter.Write(models, config, Build(), "cn");
    }

    private static string FileContent(LLMsAggregateKind kind)
    {
        var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
        var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(FixtureRepository.RootPath), config, Build());
        var path = LLMsPaths.Aggregate(ControlInventory.SanitizeProjectId(config.ProjectId), FixtureRepository.Version, kind, "cn");
        return files.Single(file => file.Path == path).Content;
    }

    private static LLMsBuildInfo Build()
    {
        return new LLMsBuildInfo(ProductVersion.Parse(FixtureRepository.Version), null, "0.0.0");
    }

    private static int Generate(string root, string version, params string[] extra)
    {
        return Program.Main(["generate", FixtureRepository.RootPath, root, "--product-version", version, .. extra]);
    }

    private static SortedDictionary<string, byte[]> SnapshotBytes(string root, string relativeDirectory)
    {
        var directory = Path.Combine(root, relativeDirectory);
        var snapshot = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var path in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
        {
            snapshot[Path.GetRelativePath(directory, path).Replace(Path.DirectorySeparatorChar, '/')] = File.ReadAllBytes(path);
        }

        return snapshot;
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
