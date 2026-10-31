using System.Text.Json;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Versioning;
using AtomUI.Tools.LLMsGenerator.Writers;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class LLMsManifestTests
{
    [Fact]
    public void VersionManifestDescribesEveryGeneratedFile()
    {
        var (files, manifestText) = GenerateInMemory("1.0.0", sourceCommit: "a1b2c3d");
        using var doc = JsonDocument.Parse(manifestText);
        var root = doc.RootElement;
        root.GetProperty("schemaVersion").GetInt32().ShouldBe(1);
        root.GetProperty("product").GetString().ShouldBe("AtomUI.Tools.Fake");
        root.GetProperty("version").GetString().ShouldBe("1.0.0");
        root.GetProperty("sourceCommit").GetString().ShouldBe("a1b2c3d");
        root.GetProperty("generator").GetProperty("name").GetString().ShouldBe("atomui-llms-gen");
        root.GetProperty("languages").EnumerateArray().Select(e => e.GetString()).ShouldBe(["cn"]);
        root.EnumerateObject().Select(p => p.Name).ShouldBe(["schemaVersion", "product", "displayName", "version", "sourceCommit",
            "generator", "description", "defaultLanguage", "languages", "indexes", "aggregates", "categories", "controls"]);
        var indexEntry = root.GetProperty("indexes")[0];
        indexEntry.GetProperty("path").GetString().ShouldBe("llms.txt");
        root.GetProperty("aggregates").EnumerateArray().Select(a => a.GetProperty("path").GetString())
            .ShouldBe(["llms-full-cn.txt", "llms-small-cn.txt", "llms-semantic-cn.md"]);
        var control = root.GetProperty("controls")[0];
        control.GetProperty("id").GetString().ShouldBe("fake-control");
        control.GetProperty("sourcePath").GetString()!.ShouldNotContain("\\");
        var index = control.GetProperty("docs").GetProperty("cn").GetProperty("index");
        var indexFile = files.Single(f => f.Path == "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md");
        index.GetProperty("path").GetString().ShouldBe("controls/fake-control/index-cn.md");
        index.GetProperty("sha256").GetString().ShouldBe(LLMsHash.Sha256(indexFile.Content));
        index.GetProperty("bytes").GetInt32().ShouldBe(LLMsHash.ByteCount(indexFile.Content));
        index.GetProperty("sections").EnumerateArray().Select(s => s.GetProperty("id").GetString()).ShouldBe(LLMsSectionIds.IndexOrder);
        control.GetProperty("docs").GetProperty("cn").GetProperty("summary").GetString().ShouldBe("触发动作并展示状态的合成控件。");
    }

    [Fact]
    public void ManifestOmitsUnknownSourceCommitAndHasNoTimestamp()
    {
        var (_, text) = GenerateInMemory("1.0.0", sourceCommit: null);
        text.ShouldNotContain("sourceCommit");
        text.ShouldNotContain("generatedAt");
        text.ShouldContain("触发动作");
        text.ShouldNotContain("\r");
        text.ShouldEndWith("}\n");
    }

    [Fact]
    public void HashIgnoresLineEndings()
    {
        LLMsHash.Sha256("a\r\nb\n").ShouldBe(LLMsHash.Sha256("a\nb\n"));
        LLMsHash.ByteCount("a\r\nb\n").ShouldBe(4);
    }

    private static (IReadOnlyList<GeneratedLLMsFile> Files, string Manifest) GenerateInMemory(string version, string? sourceCommit)
    {
        var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
        var models = FixtureRepository.ReadModels(FixtureRepository.RootPath);
        var build = new LLMsBuildInfo(ProductVersion.Parse(version), sourceCommit, "0.0.0");
        var files = LLMsDocumentationWriter.WriteAll(models, config, build);
        return (files, files.Single(f => f.Path.EndsWith("/manifest.json", StringComparison.Ordinal)).Content);
    }
}
