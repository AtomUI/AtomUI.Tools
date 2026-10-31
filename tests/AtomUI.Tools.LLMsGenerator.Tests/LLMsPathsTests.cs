using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Writers;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class LLMsPathsTests
{
    [Fact]
    public void PathsFollowVersionedLayout()
    {
        LLMsPaths.VersionRoot("P", "6.1.4").ShouldBe("P/6.1.4");
        LLMsPaths.ControlIndex("P", "6.1.4", "button", "cn").ShouldBe("P/6.1.4/controls/button/index-cn.md");
        LLMsPaths.ControlSemantic("P", "6.1.4", "button", "cn").ShouldBe("P/6.1.4/controls/button/semantic-cn.md");
        LLMsPaths.VersionIndex("P", "6.1.4", "cn", "cn").ShouldBe("P/6.1.4/llms.txt");
        LLMsPaths.VersionIndex("P", "6.1.4", "en", "cn").ShouldBe("P/6.1.4/llms-en.txt");
        LLMsPaths.Aggregate("P", "6.1.4", LLMsAggregateKind.Full, "cn").ShouldBe("P/6.1.4/llms-full-cn.txt");
        LLMsPaths.Aggregate("P", "6.1.4", LLMsAggregateKind.Small, "cn").ShouldBe("P/6.1.4/llms-small-cn.txt");
        LLMsPaths.Aggregate("P", "6.1.4", LLMsAggregateKind.Semantic, "cn").ShouldBe("P/6.1.4/llms-semantic-cn.md");
        LLMsPaths.VersionManifest("P", "6.1.4").ShouldBe("P/6.1.4/manifest.json");
        LLMsPaths.ProductEntry("P", "cn", "cn").ShouldBe("P/llms.txt");
        LLMsPaths.ProductEntry("P", "en", "cn").ShouldBe("P/llms-en.txt");
        LLMsPaths.ProductManifest("P").ShouldBe("P/manifest.json");
        LLMsPaths.RootIndex.ShouldBe("llms.txt");
        LLMsPaths.RootManifest.ShouldBe("manifest.json");
        LLMsPaths.Relative("P/6.1.4", "P/6.1.4/controls/button/index-cn.md").ShouldBe("./controls/button/index-cn.md");
        LLMsPaths.Relative("P", "P/6.1.4/llms.txt").ShouldBe("./6.1.4/llms.txt");
        LLMsPaths.Relative(string.Empty, "P/6.1.4/llms.txt").ShouldBe("./P/6.1.4/llms.txt");
    }

    [Fact]
    public void AggregateKindsHaveManifestNames()
    {
        LLMsPaths.KindName(LLMsAggregateKind.Full).ShouldBe("full");
        LLMsPaths.KindName(LLMsAggregateKind.Small).ShouldBe("small");
        LLMsPaths.KindName(LLMsAggregateKind.Semantic).ShouldBe("semantic");
    }

    [Fact]
    public void GeneratedPathRulesAreScopedToOneVersionDirectory()
    {
        GeneratedPathRules.IsGeneratedPath("P/1.0.0/llms.txt", "P/1.0.0").ShouldBeTrue();
        GeneratedPathRules.IsGeneratedPath("P/1.0.0/llms-en.txt", "P/1.0.0").ShouldBeTrue();
        GeneratedPathRules.IsGeneratedPath("P/1.0.0/llms-small-cn.txt", "P/1.0.0").ShouldBeTrue();
        GeneratedPathRules.IsGeneratedPath("P/1.0.0/llms-semantic-cn.md", "P/1.0.0").ShouldBeTrue();
        GeneratedPathRules.IsGeneratedPath("P/1.0.0/manifest.json", "P/1.0.0").ShouldBeTrue();
        GeneratedPathRules.IsGeneratedPath("P/1.0.0/controls/x/index-cn.md", "P/1.0.0").ShouldBeTrue();
        GeneratedPathRules.IsGeneratedPath("P/1.0.0/README.md", "P/1.0.0").ShouldBeFalse();
        GeneratedPathRules.IsGeneratedPath("P/1.0.1/llms.txt", "P/1.0.0").ShouldBeFalse();
        GeneratedPathRules.IsGeneratedPath("P/llms.txt", "P/1.0.0").ShouldBeFalse();
    }
}
