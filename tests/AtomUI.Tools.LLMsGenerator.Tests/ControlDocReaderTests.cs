using AtomUI.Tools.LLMsGenerator.Reader;
using AtomUI.Tools.LLMsGenerator.Verification;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class ControlDocReaderTests
{
    [Fact]
    public void ReaderUsesCurrentImplementationSectionNumbers()
    {
        var model = ReadModel("fake-control");

        model.ImplementationLifecycleSection.ShouldContain("容器准备");
        model.ImplementationAotSection.ShouldContain("AOT 边界");
        model.ImplementationInvariantsSection.ShouldContain("Current 是唯一当前步骤输入");
        model.ImplementationTestsSection.ShouldContain("fixture 测试");
    }

    [Fact]
    public void ReaderParsesExplicitMetadataAndExportTable()
    {
        var model = ReadModel("fake-control");

        model.ProjectId.ShouldBe("AtomUI.Tools.Fake");
        model.Language.ShouldBe("cn");
        model.DisplayName.ShouldBe("FakeControl");
        model.PackageName.ShouldBe("AtomUI.Desktop.Controls");
        model.DotNetNamespace.ShouldBe("AtomUI.Desktop.Controls");
        model.AxamlNamespace.ShouldBe("https://atomui.net");
        model.Status.ShouldBe("Stable");
        model.GalleryPath.ShouldBe("gallery/General/FakeControl");
        model.HasExplicitMetadata.ShouldBeTrue();
        model.HasExplicitExportSourceTable.ShouldBeTrue();
        model.HasTokenDoc.ShouldBeTrue();
        model.HasExplicitTokenSourceDescription.ShouldBeTrue();
    }

    [Fact]
    public void ReaderFallsBackToConfigDefaultsWhenMetadataIsAbsent()
    {
        using var workingCopy = FixtureRepository.CreateWorkingCopy();
        var overviewPath = Path.Combine(
            workingCopy.Root, "docs/controls/general/plain-control/overview.md");
        var overview = File.ReadAllText(overviewPath);
        File.WriteAllText(overviewPath, overview.Replace("| NuGet 包 | `AtomUI.Desktop.Controls` |\n", ""));

        var model = FixtureRepository.ReadModels(workingCopy.Root)
                                     .Single(candidate => candidate.ControlName == "plain-control");

        model.PackageName.ShouldBe("AtomUI.Fake.Controls");
        model.HasExplicitMetadata.ShouldBeFalse();
    }

    [Fact]
    public void ReaderPrefersDedicatedSemanticPartDocument()
    {
        var model = ReadModel("fake-control");

        model.SourceSemanticPartPath.ShouldNotBeNull();
        model.SourceSemanticPartRelativePath.ShouldNotBeNull();
        model.SourceSemanticPartRelativePath.ShouldEndWith("/semantic-part.md");
        model.HasExplicitSemanticParts.ShouldBeTrue();
        model.SemanticPartsMarkdown.ShouldContain("FakeControlBadgeIndicator");
        model.SemanticPartsMarkdown.ShouldContain("internal-observable");
    }

    [Fact]
    public void ReaderFallsBackToOverviewWhenDedicatedSemanticPartDocumentIsAbsent()
    {
        var model = ReadModel("plain-control");

        model.SourceSemanticPartPath.ShouldBeNull();
        model.SourceSemanticPartRelativePath.ShouldBeNull();
        model.HasExplicitSemanticParts.ShouldBeTrue();
    }

    [Fact]
    public void ReaderParsesEveryPartFromGroupedSemanticTables()
    {
        var fake = ReadModel("fake-control");
        fake.SemanticParts.Count.ShouldBe(3);
        fake.SemanticParts.ShouldAllBe(row => row.Cells.Count == 13);
        fake.SemanticParts.ShouldNotContain(row => row.Cells[0] == "Owner" || row.Cells[0] == "字段");

        var plain = ReadModel("plain-control");
        plain.SemanticParts.Count.ShouldBe(1);
        plain.SemanticParts.ShouldAllBe(row => row.Cells.Count == 13);
    }

    [Fact]
    public void ReaderExtractsTemplatePartsAndPseudoClassesFromOverview()
    {
        var model = ReadModel("fake-control");

        model.TemplatePartsMarkdown.ShouldContain("PART_Root");
        model.TemplatePartsMarkdown.ShouldContain("PART_Content");
        model.PseudoClassesMarkdown.ShouldContain(":pointerover");
        model.PseudoClassesMarkdown.ShouldContain(":pressed");
        model.PseudoClassesMarkdown.ShouldContain(":disabled");
    }

    [Fact]
    public void ReaderBuildsAbstractStructureFromControlTheme()
    {
        var model = ReadModel("fake-control");

        model.AbstractAxamlStructureMarkdown.ShouldContain("来源：`src/FakeControl/Themes/FakeControlTheme.axaml`");
        model.AbstractAxamlStructureMarkdown.ShouldContain("<Border Name=\"PART_Root\">");
        model.AbstractAxamlStructureMarkdown.ShouldContain("<Panel>");
        model.AbstractAxamlStructureMarkdown.ShouldContain("<ContentPresenter Name=\"PART_Content\" />");
        model.AbstractAxamlStructureMarkdown.ShouldContain("<Border Name=\"PART_BadgeHost\" />");
    }

    [Fact]
    public void ReaderBuildsCompositionModelFromThemesAndSourceTypes()
    {
        var model = ReadModel("fake-control");

        model.CompositionModelMarkdown.ShouldContain("### 控件角色图");
        model.CompositionModelMarkdown.ShouldContain("### 协作节点");
        model.CompositionModelMarkdown.ShouldContain("FakeControlBadgeAdorner");
        model.CompositionModelMarkdown.ShouldContain("FakeControlBadgeAdornerTheme.axaml");
        model.CompositionModelMarkdown.ShouldContain("internal-observable");
        model.CompositionModelMarkdown.ShouldContain("template-stable");
    }

    [Fact]
    public void ReaderReportsNoCompositionLayerForPlainControl()
    {
        var model = ReadModel("plain-control");

        model.CompositionModelMarkdown.ShouldBe(string.Empty);
    }

    [Fact]
    public void ReaderLinksGalleryExamples()
    {
        var model = ReadModel("fake-control");

        model.GalleryExamplesMarkdown.ShouldContain("### 基础用法");
        model.GalleryExamplesMarkdown.ShouldContain("SourceKey：`fake-basic`");
    }

    [Fact]
    public void ReaderReadsSummaryFromMetadataTable()
    {
        ReadModel("fake-control").Summary.ShouldBe("触发动作并展示状态的合成控件。");
        FixtureRepository.ReadModels(FixtureRepository.MobileRootPath).Single().Summary
                         .ShouldBe("Synthetic toggle control for English output.");
    }

    [Fact]
    public void ReaderHandlesEnglishProjectExportTable()
    {
        var model = FixtureRepository.ReadModels(FixtureRepository.MobileRootPath)
                                     .Single();

        model.ControlName.ShouldBe("fake-toggle");
        model.ProjectId.ShouldBe("AtomUI.Tools.FakeMobile");
        model.Language.ShouldBe("en");
        model.OutputIndexPath.ShouldBe("AtomUI.Tools.FakeMobile/1.0.0/controls/fake-toggle/index-en.md");
        model.HasExplicitExportSourceTable.ShouldBeTrue();
        LLMsVerifier.ValidateSource(model).ShouldBeEmpty();
    }

    private static ControlDocModel ReadModel(string controlName)
    {
        return FixtureRepository.ReadModels(FixtureRepository.RootPath)
                                .Single(model => model.ControlName == controlName);
    }
}
