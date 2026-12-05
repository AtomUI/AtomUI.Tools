using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.Extraction.Symbols;
using AtomUI.Tools.Agent.Extraction.Tests.Fixtures;
using Microsoft.CodeAnalysis;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Extraction.Tests;

public class ComponentKnowledgeTests
{
    private static KnowledgeDocument Run(IEnumerable<(string Path, string Source)> sources, KnowledgeOptions? options = null)
        => ExtractionHarness.Run(sources, options);

    private static string GeneratedJson(IEnumerable<(string Path, string Source)> sources) => KnowledgeJsonWriter.Write(Run(sources));

    private static string AvaloniaVersion()
    {
        var version = typeof(Avalonia.Controls.Button).Assembly.GetName().Version!;
        return $"{version.Major}.{version.Minor}.{version.Build}";
    }

    [Fact]
    public void DiscoversAnnotatedComponentsWithIdentity()
    {
        var facts = Run(Fixture.Basic);
        var c = facts.Components.Single(x => x.Name == "FakeButton");
        (c.Id, c.Kind, c.Category, c.Namespace).ShouldBe(("T:Fixture.FakeButton", "control", "general", "Fixture"));
        c.Summary.ShouldBe("A fake button.");
        c.BaseTypes.First().ShouldStartWith("T:Avalonia.Controls.Button@12.1.");
        // Contract: nameConflicts lists Avalonia types with the *same* name, so FakeButton has none; Fixture.Button does.
        c.NameConflicts.ShouldBeEmpty();
        facts.Components.Single(x => x.Id == "T:Fixture.Button").NameConflicts.ShouldBe(["T:Avalonia.Controls.Button"]);
        facts.Components.ShouldNotContain(x => x.Name == "InternalHelper");
    }

    [Fact]
    public void SummaryIsNormalizedToSingleLine()
        => Run(Fixture.Docs).Components.Single().Summary.ShouldBe("Shows Items of type FakeItem; use null to reset & retry.");

    [Fact]
    public void ComponentWithoutDocsOmitsSummary()
    {
        var facts = Run(Fixture.Undocumented);
        facts.Components.Single().Summary.ShouldBeNull();
        GeneratedJson(Fixture.Undocumented).ShouldNotContain("\"summary\"");
    }

    [Fact]
    public void CollectsXmlnsAndDependencies()
    {
        var facts = Run(Fixture.Basic, new KnowledgeOptions
        {
            Dependencies =
            [
                new DependencyKnowledge { PackageId = "Avalonia.Controls", Version = AvaloniaVersion() },
                new DependencyKnowledge { PackageId = "Avalonia.Base", Version = AvaloniaVersion() },
            ],
        });
        facts.Xmlns.Single().Uri.ShouldBe("https://fake.net");
        facts.Xmlns.Single().Prefix.ShouldBe("fk");
        facts.Xmlns.Single().ClrNamespaces.ShouldBe(["Fixture"]);

        var names = facts.Dependencies.Select(d => d.PackageId).ToList();
        names.ShouldContain("Avalonia.Base");
        names.ShouldContain("Avalonia.Controls");
        names.ShouldAllBe(n => n.StartsWith("Avalonia.Base", StringComparison.Ordinal) || n.StartsWith("Avalonia.Controls", StringComparison.Ordinal));
        names.ShouldBe(names.OrderBy(n => n, StringComparer.Ordinal).ToList());
        facts.Dependencies.Single(d => d.PackageId == "Avalonia.Controls").Version.ShouldBe(AvaloniaVersion());
    }

    [Fact]
    public void XmlnsAggregatesByUriAndSortsNamespaces()
    {
        var facts = Run(Fixture.MultiXmlns);
        facts.Xmlns.Select(x => x.Uri).ShouldBe(["https://fake.net", "https://zeta.net"]);
        var fake = facts.Xmlns[0];
        fake.Prefix.ShouldBe("fk");
        fake.ClrNamespaces.ShouldBe(["Fixture", "Fixture.Controls"]);
        var zeta = facts.Xmlns[1];
        zeta.Prefix.ShouldBeNull();
        zeta.ClrNamespaces.ShouldBe(["Fixture.Zeta"]);
    }

    [Fact]
    public void ComponentsAreSortedByIdWithKinds()
    {
        var facts = Run(Fixture.Kinds);
        facts.Components.Select(c => c.Id).ShouldBe([
            "T:Fixture.Kinds.Alpha",
            "T:Fixture.Kinds.FakeHelper",
            "T:Fixture.Kinds.FakeMenuItem",
            "T:Fixture.Kinds.FakeService",
            "T:Fixture.Kinds.Outer.NestedPanel",
            "T:Fixture.Kinds.Popup",
        ]);
        facts.Components.Select(c => c.Kind).ShouldBe(["control", "helper", "item", "service", "control", "control"]);
        var nested = facts.Components.Single(c => c.Name == "NestedPanel");
        nested.Namespace.ShouldBe("Fixture.Kinds");
        nested.Category.ShouldBe("other");
    }

    [Fact]
    public void OnlyPublicNotIgnoredComponentsAreEmitted()
        => Run(Fixture.Hidden).Components.Select(c => c.Id).ShouldBe(["T:Fixture.Hidden.Visible"]);

    [Fact]
    public void ControlBaseTypesStopAtControl()
    {
        var v = AvaloniaVersion();
        var button = Run(Fixture.Basic).Components.Single(c => c.Name == "FakeButton");
        button.BaseTypes.ShouldBe([
            $"T:Avalonia.Controls.Button@{v}",
            $"T:Avalonia.Controls.ContentControl@{v}",
            $"T:Avalonia.Controls.Primitives.TemplatedControl@{v}",
            $"T:Avalonia.Controls.Control@{v}",
        ]);
    }

    [Fact]
    public void NonControlBaseTypesStopBeforeObject()
    {
        var facts = Run(Fixture.Kinds);
        facts.Components.Single(c => c.Name == "FakeService").BaseTypes.ShouldBe(["T:Fixture.Kinds.FakeServiceBase"]);
        facts.Components.Single(c => c.Name == "FakeHelper").BaseTypes.ShouldBeEmpty();
    }

    [Fact]
    public void NameConflictsSearchAvaloniaControlNamespaces()
    {
        var facts = Run(Fixture.Kinds);
        facts.Components.Single(c => c.Name == "Popup").NameConflicts.ShouldBe(["T:Avalonia.Controls.Primitives.Popup"]);
        facts.Components.Single(c => c.Name == "FakeMenuItem").NameConflicts.ShouldBeEmpty();
        facts.Components.Single(c => c.Name == "Alpha").NameConflicts.ShouldBeEmpty();
    }

    [Fact]
    public void ExtractorIdentityUsesTheBaseAlgorithmAssembly()
    {
        var facts = Run(Fixture.Basic, new KnowledgeOptions { PackageId = "Fixture.Package", Version = "2.0.0-preview.1" });
        facts.Extractor.Name.ShouldBe("AtomUI.Tools.Agent.Extraction");
        var version = typeof(KnowledgeExtractor).Assembly.GetName().Version!;
        facts.Extractor.Version.ShouldBe($"{version.Major}.{version.Minor}.{version.Build}");
        facts.Assembly.PackageId.ShouldBe("Fixture.Package");
        facts.Assembly.Version.ShouldBe("2.0.0-preview.1");
        facts.Components.Select(x => x.Id).ShouldBe(["T:Fixture.Button", "T:Fixture.FakeButton"]);
    }

    [Fact]
    public void DocCommentsRenderInlineElements()
    {
        var compilation = ExtractionHarness.CreateCompilation(Fixture.RichDocs);
        var type = compilation.GetTypeByMetadataName("Fixture.RichDocs")!;
        DocComments.Summary(type.GetMembers("Run").Single())
                   .ShouldBe("Calls Run with count items of RichDocs or the runner via T.");
        DocComments.Summary(type.GetMembers("Blank").Single()).ShouldBeNull();
        DocComments.Summary(type.GetMembers("RemarksOnly").Single()).ShouldBeNull();
        DocComments.Summary(type).ShouldBeNull();
    }

    [Fact]
    public void SymbolIdsAppendVersionOnlyForMetadataSymbols()
    {
        var compilation = ExtractionHarness.CreateCompilation(Fixture.Basic);
        SymbolIds.Of(compilation.GetTypeByMetadataName("Fixture.FakeButton")!, compilation).ShouldBe("T:Fixture.FakeButton");
        var content = compilation.GetTypeByMetadataName("Avalonia.Controls.ContentControl")!.GetMembers("Content")
                                 .OfType<IPropertySymbol>().Single();
        SymbolIds.Of(content, compilation).ShouldBe($"P:Avalonia.Controls.ContentControl.Content@{AvaloniaVersion()}");
    }

    [Fact]
    public void WellKnownTypesResolveAgainstAvaloniaAndAnnotations()
    {
        var types = new WellKnownTypes(ExtractionHarness.CreateCompilation(Fixture.Basic));
        new[]
        {
            types.AvaloniaProperty, types.Control, types.ItemsControl, types.RoutedEvent, types.ContentAttribute,
            types.DependsOnAttribute, types.XmlnsDefinitionAttribute, types.XmlnsPrefixAttribute,
            types.PseudoClassesAttribute, types.TemplatePartAttribute,
            types.LLMsExportAttribute, types.LLMsExportDataTypesAttribute, types.LLMsExcludeAttribute,
        }.ShouldAllBe(t => t != null);
    }

}
