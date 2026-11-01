using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

public class TypeKnowledgeTests
{
    private static readonly Dictionary<string, string> EnabledOptions = new Dictionary<string, string>
    {
        ["build_property.AtomUIAgentKnowledge"] = "true",
    };

    private static KnowledgeDocument Run()
        => GeneratorHarness.ReadKnowledge(
            GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), Fixture.Types, EnabledOptions))!;

    private static ComponentKnowledge Component(string name) => Run().Components.Single(c => c.Name == name);

    [Fact]
    public void EnumsIncludeNullableAndFlags()
    {
        var facts = Run();
        var e = facts.Enums.Single(x => x.Name == "FakeColor");
        e.Id.ShouldBe("T:Fixture.FakeColor");
        e.Summary.ShouldBe("Color kinds.");
        e.Members.Select(m => (m.Name, m.Value)).ShouldBe([("Default", 0L), ("Primary", 1L)]);
        e.Members[1].Summary.ShouldBe("Primary color.");
        e.Members[1].Id.ShouldBe("F:Fixture.FakeColor.Primary");
        facts.Enums.Single(x => x.Name == "FakeButtons").Flags.ShouldBeTrue();
        e.Flags.ShouldBeFalse();
    }

    [Fact]
    public void EnumsComeFromMethodParametersDataTypesAndExternalAssemblies()
    {
        var facts = Run();
        facts.Enums.ShouldContain(x => x.Name == "FakeButtons");
        facts.Enums.ShouldContain(x => x.Name == "FakeDataKind");
        facts.Enums.ShouldNotContain(x => x.Name == "FakeUnused");
        facts.Enums.ShouldNotContain(x => x.Name == "FakeInternal");
        var external = facts.Enums.Single(x => x.Name == "HorizontalAlignment");
        external.Id.ShouldStartWith("T:Avalonia.Layout.HorizontalAlignment@");
        external.Members.Count.ShouldBeGreaterThan(0);
        facts.Enums.Select(x => x.Id).ShouldBe(facts.Enums.Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal).ToList());
    }

    [Fact]
    public void EnumValuesUseUncheckedLongConversion()
    {
        var huge = Run().Enums.Single(x => x.Name == "FakeHuge");
        huge.Members.Select(m => (m.Name, m.Value)).ShouldBe([("Small", 1L), ("Huge", -1L)]);
        Run().Enums.Single(x => x.Name == "FakeDataKind").Members.Select(m => m.Value).ShouldBe([1L, 2L]);
    }

    [Fact]
    public void DataTypesDescribePublicExportedTypes()
    {
        var facts = Run();
        facts.DataTypes.Select(x => x.Name).ShouldBe(["FakeRecordData", "FakeTabData", "IFakeTabData"]);
        var data = facts.DataTypes.Single(x => x.Name == "FakeTabData");
        data.Kind.ShouldBe("class");
        data.Namespace.ShouldBe("Fixture");
        data.Implements.ShouldBe(["T:Fixture.IFakeTabData"]);
        data.Properties.Select(p => p.Name).ShouldBe(["Kind", "Title"]);
        data.Properties.ShouldAllBe(p => p.Kind == "clr" && p.DeclaredBy == "T:Fixture.FakeTabData");
        facts.DataTypes.Single(x => x.Name == "FakeRecordData").Kind.ShouldBe("record");
        var contract = facts.DataTypes.Single(x => x.Name == "IFakeTabData");
        contract.Kind.ShouldBe("interface");
        contract.Properties.Single().Summary.ShouldBe("The tab title.");
    }

    [Fact]
    public void ItemDataLinksControlToDataContracts()
    {
        var tabs = Component("FakeTabs");
        var link = tabs.ItemData.ShouldHaveSingleItem();
        link.ItemsProperty.ShouldBe("P:Avalonia.Controls.ItemsControl.ItemsSource");
        link.DataType.ShouldBe("T:Fixture.IFakeTabData");
        link.Implementations.ShouldBe(["T:Fixture.FakeTabData"]);
        Run().DataTypes.Single(x => x.Name == "FakeTabData").Implements.ShouldBe(["T:Fixture.IFakeTabData"]);

        // One items property per export: the unresolved one lives on its own component.
        var missing = Component("FakeRecordTabs").ItemData.ShouldHaveSingleItem();
        missing.ItemsProperty.ShouldBe("P:Fixture.FakeRecordTabs.Missing");
        missing.Implementations.ShouldBe(["T:Fixture.FakeRecordData"]);
    }

    [Fact]
    public void PseudoClassesAndTemplateParts()
    {
        var c = Component("FakeButton");
        // Avalonia's own Control pseudo classes (:disabled, :focus, ...) come along with the base chain.
        var names = c.PseudoClasses.Select(p => p.Name).ToList();
        names.ShouldBe(names.OrderBy(n => n, StringComparer.Ordinal).ToList());
        names.ShouldContain(":base");
        names.ShouldContain(":danger");
        names.ShouldContain(":pointerover");
        names.Count(n => n == ":loading").ShouldBe(1);
        c.PseudoClasses.Single(p => p.Name == ":loading").Summary.ShouldBe("Loading state.");
        c.PseudoClasses.Single(p => p.Name == ":danger").Summary.ShouldBeNull();
        c.PseudoClasses.Single(p => p.Name == ":plain").Summary.ShouldBeNull();
        c.PseudoClasses.Single(p => p.Name == ":base").Summary.ShouldBeNull();

        c.TemplateParts.Select(t => (t.Name, t.Type, t.Stability)).ShouldBe(
        [
            ("PART_Base", "T:Avalonia.Controls.Control@" + AvaloniaVersion(), "internal-observable"),
            ("PART_Dup", "T:Avalonia.Controls.TextBlock@" + AvaloniaVersion(), "internal-observable"),
            ("PART_Icon", "T:Avalonia.Controls.Control@" + AvaloniaVersion(), "internal-observable"),
        ]);
    }

    private static string AvaloniaVersion()
    {
        var version = typeof(Avalonia.Controls.Button).Assembly.GetName().Version!;
        return $"{version.Major}.{version.Minor}.{version.Build}";
    }
}
