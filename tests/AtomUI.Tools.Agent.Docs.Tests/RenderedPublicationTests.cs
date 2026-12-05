using AtomUI.Tools.Agent.Docs.Publish;
using AtomUI.Tools.Agent.Docs.Verification;
using AtomUI.Tools.Agent.Knowledge;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed partial class PublicationTests
{
    [Fact]
    public void LocalizedPagesAndManifestDescribeTheSameFiles()
    {
        var bundle = Fixture.Bundle("Core", "1.0.0");
        bundle.Provenance.ConformanceLevel = "L2";
        var local = LocalizedText.Of("cn", "中文正文");
        local.Set("en", "English content");
        bundle.Components[0].LocalizedSummary = local;
        bundle.Components[0].Narrative = new ComponentNarrativeKnowledge { Usage = local, NotUsage = local, Pitfalls = local, Rules = ["R-EXAMPLE"] };
        bundle.Components.Add(new ComponentKnowledge { Kind = "item", Category = "general", Name = "ButtonItem", Id = "T:Fixture.ButtonItem",
            Assembly = "Core.Controls", Namespace = "Fixture", NarrativeOf = "T:Fixture.Button",
            Properties = [new() { Id = "P:Fixture.ButtonItem.Value", DeclaredBy = "T:Fixture.ButtonItem", Name = "Value", Type = "int" }] });
        bundle.Components.Add(new ComponentKnowledge { Kind = "service", Category = "feedback", Name = "Notify", Id = "T:Fixture.Notify",
            Assembly = "Core.Controls", Namespace = "Fixture", LocalizedSummary = LocalizedText.Of("cn", "通知"),
            Methods = [new() { Id = "M:Fixture.Notify.Open", DeclaredBy = "T:Fixture.Notify", Name = "Open", Signature = "Open()" }] });
        bundle.Components.Add(new ComponentKnowledge { Kind = "helper", Category = "general", Name = "Assist", Id = "T:Fixture.Assist",
            Assembly = "Core.Controls", Namespace = "Fixture",
            Properties = [new() { Id = "P:Fixture.Assist.Enabled", DeclaredBy = "T:Fixture.Assist", Name = "Enabled", Type = "bool",
                Kind = "attached", AttachedTargetType = "Fixture.Host", TemplateOf = "P:Fixture.Assist.Unrelated" }] });
        bundle.Guides.Add(new BundleGuide { Id = "setup", Kind = "setup", Content = LocalizedText.Of("cn", "## 安装\n\nUse Assist.") });
        bundle.Rules.Add(new BundleRule { Id = "R-EXAMPLE", Level = "must", Statement = local, BadExample = "<Wrong/>", GoodExample = "<Right/>" });
        var result = RenderedVersion.Build(bundle);
        var manifest = result.Manifest;
        Assert.Equal("T:Fixture.Button", Assert.Single(manifest.Controls).Entry);
        Assert.Null(Assert.Single(manifest.Services).Docs["cn"].Semantic);
        Assert.False(manifest.Services[0].Docs.ContainsKey("en"));
        Assert.Equal(new[] { "setup", "rules", "api" }, manifest.Pages.Select(p => p.Id));
        var root = manifest.Controls[0].Docs["en"].Index;
        Assert.Contains(root.Sections!, s => s.Id == "not-usage" && s.Title == "When not to use");
        Assert.Contains("ButtonItem", LibraryJson.ReadText(result.Files[root.Path]), StringComparison.Ordinal);
        Assert.Contains("guides/rules-en.md#r-example", LibraryJson.ReadText(result.Files[root.Path]), StringComparison.Ordinal);
        Assert.Contains("Host", LibraryJson.ReadText(result.Files["api-en.md"]), StringComparison.Ordinal);
        Assert.DoesNotContain("Unrelated", LibraryJson.ReadText(result.Files["api-en.md"]), StringComparison.Ordinal);
        Assert.DoesNotContain("services/notify", LibraryJson.ReadText(result.Files["llms-en.txt"]), StringComparison.Ordinal);
        Assert.DoesNotContain("## When not to use", LibraryJson.ReadText(result.Files["llms-small-en.txt"]), StringComparison.Ordinal);
        Assert.Contains("## When not to use", LibraryJson.ReadText(result.Files["llms-full-en.txt"]), StringComparison.Ordinal);
        Assert.All(manifest.Artifacts(), item => Assert.Equal(item.Sha256, LibraryJson.Hash(item.Path, result.Files[item.Path]).Sha256));
    }

    [Fact]
    public async Task CleanSourceRehearsalOmitsTheCommit()
    {
        using var fixture = new Fixture();
        var repo = fixture.FakeSource("Core");
        fixture.Manifest(repo, "Core", "1.0.0");
        var commit = fixture.Detached(repo, "clean rehearsal");
        var root = fixture.Path("library");
        var contradictory = await fixture.Run("generate", repo, root, "--allow-dirty", "--source-commit", commit);
        Assert.NotEqual(0, contradictory.ExitCode);
        await fixture.Ok("generate", repo, root, "--allow-dirty");
        var bundle = BundleJsonReader.Read(File.ReadAllText(fixture.Path("library/Core/1.0.0/bundle.json")));
        Assert.Null(bundle.Provenance.SourceCommit);
    }

    [Theory]
    [InlineData("# Index\n\n## Docs\n\nText\n")]
    [InlineData("# Index\n\n> Summary\n\n## Optional\n\n- [A](./a)\n\n## Docs\n\n- [B](./b)\n")]
    [InlineData("# Index\n\n> Summary\n\n### Deep\n")]
    public void MigratedIndexValidatorRejectsInvalidStructure(string content)
    {
        Assert.NotEmpty(LLMsTxtStructure.Validate("llms.txt", content));
        Assert.False(LLMsTxtStructure.IsIndexFile("llms-small-en.txt"));
    }
}
