using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class ControlInventoryTests
{
    [Fact]
    public void InventoryDiscoversFixtureControlsWithStableOutputPaths()
    {
        var config = new LLMsControlSetConfig
        {
            Id = "desktop",
            Platform = "desktop",
            DocsRoot = "docs/controls",
            GalleryRoot = "gallery",
            SourceRoots = ["src"],
            Categories = [Category("general")]
        };

        var controls = ControlInventory.Discover(FixtureRepository.RootPath, config, "AtomUI.Tools.Fake", FixtureRepository.Version, "cn");

        controls.Count.ShouldBe(2);
        controls.Select(control => control.Name).ShouldBe(["fake-control", "plain-control"]);
        controls.ShouldAllBe(control => control.Category == "general");
        controls.ShouldAllBe(control => control.ProjectId == "AtomUI.Tools.Fake");
        controls.ShouldAllBe(control => control.Language == "cn");
        controls.ShouldAllBe(control => control.Version == "1.0.0");

        controls.ShouldContain(control => control.Name == "fake-control" &&
                                          control.SemanticPartPath != null &&
                                          control.SemanticPartPath.EndsWith("semantic-part.md", StringComparison.Ordinal) &&
                                          control.TokenPath != null &&
                                          control.OutputIndexPath == "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md" &&
                                          control.OutputSemanticPath == "AtomUI.Tools.Fake/1.0.0/controls/fake-control/semantic-cn.md");

        controls.ShouldContain(control => control.Name == "plain-control" &&
                                          control.SemanticPartPath == null &&
                                          control.TokenPath == null &&
                                          control.OutputIndexPath == "AtomUI.Tools.Fake/1.0.0/controls/plain-control/index-cn.md" &&
                                          control.OutputSemanticPath == "AtomUI.Tools.Fake/1.0.0/controls/plain-control/semantic-cn.md");

        controls.ShouldAllBe(control => File.Exists(control.OverviewPath));
        controls.ShouldAllBe(control => File.Exists(control.ImplementationPath));
        controls.ShouldAllBe(control => File.Exists(control.ChangelogPath));
    }

    [Fact]
    public void InventoryUsesConfiguredLanguageForOutputFileNames()
    {
        var config = new LLMsControlSetConfig
        {
            Id = "mobile",
            Platform = "mobile",
            DocsRoot = "docs/controls/mobile",
            GalleryRoot = "gallery-mobile",
            SourceRoots = ["src"],
            Categories = [Category("general")]
        };

        var controls = ControlInventory.Discover(FixtureRepository.MobileRootPath, config, "AtomUI.Tools.FakeMobile", FixtureRepository.Version, "en");

        controls.Count.ShouldBe(1);
        var toggle = controls.Single();
        toggle.Name.ShouldBe("fake-toggle");
        toggle.Language.ShouldBe("en");
        toggle.OutputIndexPath.ShouldBe("AtomUI.Tools.FakeMobile/1.0.0/controls/fake-toggle/index-en.md");
        toggle.OutputSemanticPath.ShouldBe("AtomUI.Tools.FakeMobile/1.0.0/controls/fake-toggle/semantic-en.md");
    }

    [Fact]
    public void InventoryHonorsConfiguredCategoryOrder()
    {
        var config = new LLMsControlSetConfig
        {
            Id = "desktop",
            Platform = "desktop",
            DocsRoot = "docs/controls",
            GalleryRoot = "gallery",
            SourceRoots = ["src"],
            Categories = [Category("window"), Category("general")]
        };

        var controls = ControlInventory.Discover(FixtureRepository.RootPath, config, "AtomUI.Tools.Fake", FixtureRepository.Version, "cn");

        controls.Select(control => control.Category).ShouldAllBe(category => category == "general");
        controls.Select(control => control.Name).ShouldBe(["fake-control", "plain-control"]);
    }

    private static LLMsCategoryConfig Category(string id)
    {
        return new LLMsCategoryConfig { Id = id, Titles = new Dictionary<string, string> { ["cn"] = id } };
    }
}
