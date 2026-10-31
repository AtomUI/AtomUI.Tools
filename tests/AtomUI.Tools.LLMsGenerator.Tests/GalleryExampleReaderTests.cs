using AtomUI.Tools.LLMsGenerator.Reader;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class GalleryExampleReaderTests
{
    [Fact]
    public void ReaderExtractsExamplesFromShowCaseAndResolvesLocalization()
    {
        var markdown = GalleryExampleReader.ReadMarkdown(
            FixtureRepository.RootPath,
            "gallery/General/FakeControl",
            "FakeControl",
            FixtureRepository.CompileForbiddenPatterns(FixtureRepository.RootPath));

        markdown.ShouldContain("### 基础用法");
        markdown.ShouldContain("SourceKey：`fake-basic`");
        markdown.ShouldContain("```axaml");
        markdown.ShouldContain("标签内容");
    }

    [Fact]
    public void ReaderDropsExamplesWithBlockedTerms()
    {
        var markdown = GalleryExampleReader.ReadMarkdown(
            FixtureRepository.RootPath,
            "gallery/General/FakeControl",
            "FakeControl",
            FixtureRepository.CompileForbiddenPatterns(FixtureRepository.RootPath));

        markdown.ShouldNotContain("fake-blocked");
    }

    [Fact]
    public void ReaderKeepsBlockedExamplesWhenNoForbiddenPatternsConfigured()
    {
        var markdown = GalleryExampleReader.ReadMarkdown(
            FixtureRepository.RootPath,
            "gallery/General/FakeControl",
            "FakeControl",
            []);

        markdown.ShouldContain("阻断示例");
        markdown.ShouldContain("fake-blocked");
    }

    [Fact]
    public void ReaderSupportsSpecificShowCaseFile()
    {
        var markdown = GalleryExampleReader.ReadMarkdown(
            FixtureRepository.RootPath,
            "gallery/General/FakeControl/Views/FakeControlShowCase.axaml",
            "FakeControl",
            FixtureRepository.CompileForbiddenPatterns(FixtureRepository.RootPath));

        markdown.ShouldContain("SourceKey：`fake-basic`");
    }

    [Fact]
    public void ReaderReportsMissingGalleryDirectory()
    {
        var markdown = GalleryExampleReader.ReadMarkdown(
            FixtureRepository.RootPath,
            "gallery/General/DoesNotExist",
            "Missing",
            []);

        markdown.ShouldContain("当前不存在");
    }
}
