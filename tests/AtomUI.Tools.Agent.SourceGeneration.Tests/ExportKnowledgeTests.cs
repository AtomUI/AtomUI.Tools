using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;
using Microsoft.CodeAnalysis;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

/// <summary>Knowledge produced from the assembly-level LLMs export declarations (<c>Properties/LLMsExports.cs</c>).</summary>
public class ExportKnowledgeTests
{
    private static readonly Dictionary<string, string> EnabledOptions = new Dictionary<string, string>
    {
        ["build_property.AtomUIAgentKnowledge"] = "true",
    };

    private static GeneratorRunResult RunGenerator(IEnumerable<(string Path, string Source)> sources)
    {
        IEnumerable<MetadataReference>? references = null;
        if (ReferenceEquals(sources, Fixture.CrossAssembly))
        {
            references = [GeneratorHarness.CreateCompilation(Fixture.OtherAssembly, "Other").ToMetadataReference()];
        }

        return GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), sources, EnabledOptions, references: references);
    }

    private static KnowledgeDocument Knowledge(IEnumerable<(string Path, string Source)> sources)
        => GeneratorHarness.ReadKnowledge(RunGenerator(sources))!;

    private static ComponentKnowledge Component(IEnumerable<(string Path, string Source)> sources, string name)
        => Knowledge(sources).Components.Single(c => c.Name == name);

    [Fact]
    public void ExcludeMatchesAvaloniaFieldWithoutWrapper()
    {
        var button = Component(Fixture.Exclusions, "FakeButton");
        button.Properties.ShouldNotContain(p => p.Name == "IsUsedInCompactSpace");
        button.Properties.ShouldContain(p => p.Name == "IsCompact");
    }

    [Fact]
    public void ExcludeMatchesRegisteredNames()
    {
        var dialog = Component(Fixture.RegisteredNameExclusions, "FakeDialog");
        dialog.Events.ShouldContain(e => e.Name == "Closed");
        dialog.Events.ShouldNotContain(e => e.Name == "Shown");
        dialog.Properties.ShouldNotContain(p => p.Name == "Pinned");
    }

    [Fact]
    public void ExcludedMemberIsHiddenInDerivedComponents()
    {
        var derived = Component(Fixture.Exclusions, "FakeDerivedButton");
        derived.Properties.ShouldNotContain(p => p.Name == "IsUsedInCompactSpace");
        derived.Properties.ShouldContain(p => p.Name == "IsCompact");
    }

    [Fact]
    public void ItemDataFromReferencedAssemblyAutoExportsLocalImplementations()
    {
        var c = Component(Fixture.CrossAssembly, "FakeSelect");
        c.ItemData.Single().ShouldSatisfyAllConditions(
            i => i.DataType.ShouldStartWith("T:Other.IOtherOption@"),
            i => i.ItemsProperty.ShouldBe("P:Fixture.FakeSelect.OptionsSource"),
            i => i.Implementations.ShouldBe(["T:Fixture.FakeOption"]));
        Knowledge(Fixture.CrossAssembly).DataTypes.Select(d => d.Name).ShouldBe(["FakeOption"]);
    }

    [Fact]
    public void UnexportedPublicControlIsNotEmitted()
        => Knowledge(Fixture.Exclusions).Components.Select(c => c.Name).ShouldBe(
            ["FakeButton", "FakeDerivedButton", "FakeSelect", "FakeTabItem", "FakeTabs"]);

    [Fact]
    public void AutoExportedDataTypeCanBeExcluded()
    {
        var facts = Knowledge(Fixture.Exclusions);
        facts.DataTypes.Select(d => d.Name).ShouldBe(["FakeOtherTabData", "IFakeTabData"]);
        facts.Components.Single(c => c.Name == "FakeTabs").ItemData.Single().Implementations.ShouldBe(["T:Fixture.FakeOtherTabData"]);
    }

    [Fact]
    public void KindCategoryAndGroupComeFromDeclarations()
    {
        var facts = Knowledge(Fixture.Exclusions);
        facts.Components.Select(c => (c.Name, c.Kind, c.Category, c.Group)).ShouldBe(
        [
            ("FakeButton", "control", "general", (string?)null),
            ("FakeDerivedButton", "control", "general", "buttons"),
            ("FakeSelect", "control", "data-entry", "pickers"),
            ("FakeTabItem", "item", "navigation", null),
            ("FakeTabs", "control", "navigation", null),
        ]);
    }

    [Fact]
    public void GroupIsWrittenAfterCategory()
    {
        var json = RunGenerator(Fixture.Exclusions).GeneratedSources.Single().SourceText.ToString();
        json.ShouldContain("\"\"category\"\": \"\"data-entry\"\",\n      \"\"group\"\": \"\"pickers\"\",\n      \"\"namespace\"\"");
        json.ShouldNotContain("\"\"group\"\": \"\"\"\"");
    }

    [Fact]
    public void BlankGroupIsNotWritten()
    {
        var facts = Knowledge(Fixture.GroupProblems);
        facts.Components.Where(c => c.Name is "FakeTabs" or "FakeTabItem").Select(c => c.Group).ShouldBe([null, null]);
        var json = RunGenerator(Fixture.GroupProblems).GeneratedSources.Single().SourceText.ToString();
        json.ShouldNotContain("\"\"group\"\": \"\"\"\"");
        json.ShouldNotContain("\"\"group\"\": \"\" \"\"");
    }
}
