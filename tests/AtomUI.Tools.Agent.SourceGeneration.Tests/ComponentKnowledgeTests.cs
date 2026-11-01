using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;
using Microsoft.CodeAnalysis;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

public class ComponentKnowledgeTests
{
    private static Dictionary<string, string> Options(params (string Key, string Value)[] extra)
    {
        var options = new Dictionary<string, string>
        {
            ["build_property.AtomUIAgentKnowledge"] = "true",
        };
        foreach (var (key, value) in extra)
        {
            options[key] = value;
        }

        return options;
    }

    private static KnowledgeDocument Run(IEnumerable<(string Path, string Source)> sources, params (string Key, string Value)[] options)
        => GeneratorHarness.ReadKnowledge(GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), sources, Options(options)))!;

    private static string GeneratedJson(IEnumerable<(string Path, string Source)> sources)
        => GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), sources, Options()).GeneratedSources.Single().SourceText.ToString();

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
        var facts = Run(Fixture.Basic, ("build_property.AtomUIAgentKnowledgeDependencyPrefixes", "Avalonia.Base;Avalonia.Controls"));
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
    public void DefaultDependencyPrefixExcludesAnnotationsAndAvalonia()
    {
        var facts = Run(Fixture.Basic);
        facts.Dependencies.ShouldAllBe(d => d.PackageId.StartsWith("AtomUI.", StringComparison.Ordinal));
        facts.Dependencies.ShouldNotContain(d => d.PackageId == "AtomUI.Tools.Agent.Annotations");
        // The package's lib/ compile reference (for product generators) is tooling, never a product dependency.
        facts.Dependencies.ShouldNotContain(d => d.PackageId == "AtomUI.Tools.Agent.SourceGeneration");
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
    public void ProductGeneratorReportsBaseAlgorithmAsExtractor()
    {
        var facts = GeneratorHarness.ReadKnowledge(GeneratorHarness.Run(
            new ProductGenerator(), Fixture.Basic, Options(("build_property.AtomUIAgentKnowledgeGenerator", "atomui"))))!;
        facts.Extractor.Name.ShouldBe("AtomUI.Tools.Agent.SourceGeneration");
        var version = typeof(AgentKnowledgeGenerator).Assembly.GetName().Version!;
        facts.Extractor.Version.ShouldBe($"{version.Major}.{version.Minor}.{version.Build}");
        facts.Components.Select(x => x.Id).ShouldBe(["T:Fixture.Button", "T:Fixture.FakeButton"]);
    }

    [Fact]
    public void GeneratorIdIsCaseInsensitive()
    {
        GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), Fixture.Basic, Options(("build_property.AtomUIAgentKnowledgeGenerator", "Default")))
                        .GeneratedSources.Length.ShouldBe(1);
        var product = Options(("build_property.AtomUIAgentKnowledgeGenerator", "AtomUI"));
        GeneratorHarness.Run(new ProductGenerator(), Fixture.Basic, product).GeneratedSources.Length.ShouldBe(1);
        GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), Fixture.Basic, product).GeneratedSources.ShouldBeEmpty();
    }

    [Fact]
    public void DocCommentsRenderInlineElements()
    {
        var compilation = GeneratorHarness.CreateCompilation(Fixture.RichDocs);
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
        var compilation = GeneratorHarness.CreateCompilation(Fixture.Basic);
        SymbolIds.Of(compilation.GetTypeByMetadataName("Fixture.FakeButton")!, compilation).ShouldBe("T:Fixture.FakeButton");
        var content = compilation.GetTypeByMetadataName("Avalonia.Controls.ContentControl")!.GetMembers("Content")
                                 .OfType<IPropertySymbol>().Single();
        SymbolIds.Of(content, compilation).ShouldBe($"P:Avalonia.Controls.ContentControl.Content@{AvaloniaVersion()}");
    }

    [Fact]
    public void WellKnownTypesResolveAgainstAvaloniaAndAnnotations()
    {
        var types = new WellKnownTypes(GeneratorHarness.CreateCompilation(Fixture.Basic));
        new[]
        {
            types.AvaloniaProperty, types.Control, types.ItemsControl, types.RoutedEvent, types.ContentAttribute,
            types.DependsOnAttribute, types.XmlnsDefinitionAttribute, types.XmlnsPrefixAttribute,
            types.PseudoClassesAttribute, types.TemplatePartAttribute,
            types.LLMsExportAttribute, types.LLMsExportDataTypesAttribute, types.LLMsExcludeAttribute,
        }.ShouldAllBe(t => t != null);
    }

    [Fact]
    public void ManifestNamespaceHandlesLeadingDigitAndEmptyName()
    {
        ManifestSourceWriter.GetNamespace("2Lib.Core").ShouldBe("AtomUI.Tools.Agent.Generated._2Lib_Core");
        ManifestSourceWriter.GetNamespace("").ShouldBe("AtomUI.Tools.Agent.Generated.Assembly");
    }

    private sealed class ProductGenerator : AgentKnowledgeGenerator
    {
        protected override string GeneratorId => "atomui";
    }
}
