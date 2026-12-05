using System.Text.Json;
using AtomUI.Tools.Agent.Extraction.Contributors;
using AtomUI.Tools.Agent.Extraction.Rules;
using AtomUI.Tools.Agent.Extraction.Tests.Fixtures;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Extraction.Tests;

public sealed class ThemeKnowledgeTests
{
    [Fact]
    public void ExtractsPublicSemanticPartAndStaticTokensFromMappedSymbols()
    {
        var context = Build();
        var document = KnowledgeExtractor.Extract(context);
        var component = document.Components.Single();
        var icon = component.SemanticParts.Single(p => p.Name == "icon");
        icon.StyleType.ShouldBe("T:Fixture.Generated.FirstIconStyle");
        icon.ContractType.ShouldStartWith("T:Avalonia.Controls.Border@");
        icon.Cardinality.ShouldBe("optional");
        icon.Customization.ShouldBe("selector-and-theme");
        icon.SelectorClass.ShouldBe("semantic-icon");
        icon.CrossVisualRoot.ShouldBeTrue();
        icon.RuntimeCreated.ShouldBeTrue();
        icon.Since.ShouldBe("2.0.0");
        component.SemanticParts.Single(p => p.Name == "body.content").StyleType.ShouldBeNull();
        component.SemanticParts.ShouldNotContain(p => p.Name == "unexported");

        var set = component.ControlTokens!;
        set.Id.ShouldBe("T:Fixture.FirstToken");
        set.KindType.ShouldBe("T:Fixture.Generated.Choices");
        set.Tokens.Select(t => (t.Name, t.Type)).ShouldBe([("Inherited", "int"), ("Spacing", "int")]);
        set.Tokens[1].Summary.ShouldBe("The nearest spacing token.");
        document.StandaloneControlTokens.Single().Id.ShouldBe("T:Fixture.DetachedToken");
        document.StandaloneControlTokens.Single().Identity.ShouldBeNull();
        document.GlobalTokens.Select(t => (t.Name, t.Layer)).ShouldBe([("Detail", "alias"), ("Primary", "seed"), ("Secondary", "map")]);
        ThemeDiagnostics(context).Select(d => d.Id).ShouldBe(["ATOMUIAGENT015"]);

        var json = KnowledgeJsonWriter.Write(document);
        json.ShouldNotContain("\"values\"");
        json.ShouldNotContain("\"expression\"");
        KnowledgeJsonWriter.Write(KnowledgeJsonReader.Read(json)).ShouldBe(json);
    }

    [Fact]
    public void ResolvesRolesFromAnEmittedReference()
    {
        var provider = ExtractionHarness.CreateCompilation(
            [("Provider/Properties/LLMsExports.cs", ThemeFixture.Mappings), ("Provider/Types.cs", ThemeFixture.Provider)], "Fixture.Provider");
        using var pe = new MemoryStream();
        var emit = provider.Emit(pe, cancellationToken: TestContext.Current.CancellationToken);
        emit.Success.ShouldBeTrue(string.Join("\n", emit.Diagnostics));
        var context = Build(mappings: "", provider: "", references: [MetadataReference.CreateFromImage(pe.ToArray())]);
        var component = KnowledgeExtractor.Extract(context).Components.Single();
        component.SemanticParts.Select(p => p.Name).ShouldBe(["body.content", "icon"]);
        component.ControlTokens!.KindType.ShouldBe("T:Fixture.Generated.Choices");
        ThemeDiagnostics(context).ShouldNotContain(d => d.Id == "ATOMUIAGENT013" || d.Id == "ATOMUIAGENT014" || d.Id == "ATOMUIAGENT016");
    }

    [Theory]
    [InlineData("missing-version", "ATOMUIAGENT013", "missing ContractVersion")]
    [InlineData("unknown-version", "ATOMUIAGENT013", "unsupported ContractVersion '9'")]
    [InlineData("unknown-type", "ATOMUIAGENT013", "could not resolve")]
    [InlineData("unknown-method", "ATOMUIAGENT013", "could not resolve")]
    [InlineData("invalid-shape", "ATOMUIAGENT014", "does not meet")]
    public void DiagnosesInvalidMappings(string change, string id, string message)
    {
        var mappings = change switch
        {
            "missing-version" => string.Join('\n', ThemeFixture.Mappings.Split('\n').Where(line => !line.Contains("ContractVersion"))),
            "unknown-version" => ThemeFixture.Mappings.Replace("ContractVersion\", \"1\"", "ContractVersion\", \"9\""),
            "unknown-type" => ThemeFixture.Mappings.Replace("Fixture.Theme.PartAttribute", "Fixture.Theme.DoesNotExist"),
            "unknown-method" => ThemeFixture.Mappings + "\n[assembly: System.Reflection.AssemblyMetadata(\"AtomUIAgent.Theme.TokenSnapshotProvider\", \"Fixture.Theme.Snapshots::Missing\")]",
            _ => ThemeFixture.Mappings.Replace("Fixture.Theme.PartAttribute", "Fixture.Theme.ControlTokensAttribute"),
        };
        var context = Build(mappings);
        var diagnostic = ThemeDiagnostics(context).Single(d => d.Id == id);
        diagnostic.GetMessage().ShouldContain(message);
        diagnostic.GetMessage().ShouldContain("FixtureLib");
        diagnostic.Location.SourceTree!.FilePath.ShouldBe("Properties/LLMsExports.cs");

        var configured = RuleRunner.Check(context, new Dictionary<string, DiagnosticSeverity> { [id] = DiagnosticSeverity.Error });
        configured.Single(d => d.Id == id).Severity.ShouldBe(DiagnosticSeverity.Error);
        if (change is "missing-version" or "unknown-version")
        {
            var manifest = KnowledgeExtractor.Extract(context);
            manifest.Components.Single().SemanticParts.ShouldBeEmpty();
            manifest.Components.Single().ControlTokens.ShouldBeNull();
            manifest.GlobalTokens.ShouldBeEmpty();
        }
    }

    [Fact]
    public void SnapshotProviderIsBoundWithoutExecutingIt()
    {
        var mappings = ThemeFixture.Mappings +
            "\n[assembly: System.Reflection.AssemblyMetadata(\"AtomUIAgent.Theme.TokenSnapshotProvider\", \"Fixture.Theme.Snapshots::Export\")]";
        var context = Build(mappings);
        ThemeDiagnostics(context).ShouldNotContain(d => d.Id == "ATOMUIAGENT013" || d.Id == "ATOMUIAGENT014");
        KnowledgeExtractor.Extract(context).Components.Single().ControlTokens.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("missing-member", "lacks Inherited")]
    [InlineData("missing-extension", "expected one")]
    public void MissingTokenReferenceRetainsStaticFacts(string change, string message)
    {
        var source = change == "missing-member"
            ? ThemeFixture.Generated.Replace("Spacing, Inherited, Primary", "Spacing, Primary")
            : ThemeFixture.Generated.Replace("FirstTokenResourceExtension", "DifferentName");
        var context = Build(generated: source);
        var diagnostic = ThemeDiagnostics(context).Single(d => d.Id == "ATOMUIAGENT016");
        diagnostic.GetMessage().ShouldContain(message);
        diagnostic.Location.SourceTree!.FilePath.ShouldBe("Controls.cs");
        var document = KnowledgeExtractor.Extract(context);
        document.Components.Single().ControlTokens!.KindType.ShouldBeNull();
        document.Components.Single().ControlTokens!.Tokens.Count.ShouldBe(2);
    }

    [Fact]
    public void ReadsThemeDefaultsBySymbolAndKeepsRegisterFirst()
    {
        var document = KnowledgeExtractor.Extract(Build(theme: ThemeFixture.Theme));
        var accent = document.Components.Single().Properties.Single(p => p.Name == "Accent");
        accent.Defaults.Select(d => (d.Source, d.Value, d.Condition, d.TokenRef)).ShouldBe([
            ("register", "1", null, null),
            ("theme", "4", null, null),
            ("theme", null, null, "SharedKind.Primary"),
            ("theme", null, "[Accent=7]", "Choices.Spacing"),
            ("theme", null, null, null),
        ]);
        var template = document.Components.Single().AbstractTemplate!;
        template.Root.Type.ShouldStartWith("T:Avalonia.Controls.Border@");
        template.Root.Name.ShouldBe("PART_Frame");
        template.Root.Stability.ShouldBe("internal-observable");
        template.Root.Children.Single().Name.ShouldBe("PART_Inner");
        template.Root.Children.Single().Stability.ShouldBe("internal-observable");
    }

    [Theory]
    [InlineData("{g:UnknownResource Primary}")]
    [InlineData("{g:SharedResource Absent}")]
    [InlineData("{g:SharedResource UnknownArgument=Primary}")]
    [InlineData("{Binding Accent}")]
    public void UnknownThemeReferencesKeepOnlyTheSetterFact(string value)
    {
        var theme = ThemeFixture.Theme.Replace("{g:SharedResource Primary}", value, StringComparison.Ordinal);
        var component = KnowledgeExtractor.Extract(Build(theme: theme)).Components.Single();
        var defaults = component.Properties.Single(p => p.Name == "Accent").Defaults;
        defaults[2].Source.ShouldBe("theme");
        defaults[2].Value.ShouldBeNull();
        defaults[2].TokenRef.ShouldBeNull();
    }

    [Fact]
    public void NamedTokenArgumentMustBindToAnEnumProperty()
    {
        var theme = ThemeFixture.Theme.Replace("{g:SharedResource Primary}", "{g:SharedResource Kind=Primary}", StringComparison.Ordinal);
        var component = KnowledgeExtractor.Extract(Build(theme: theme)).Components.Single();
        component.Properties.Single(p => p.Name == "Accent").Defaults[2].TokenRef.ShouldBe("SharedKind.Primary");
    }

    [Fact]
    public void RoleIdentityRemainsBoundToItsDefiningAssembly()
    {
        using var first = new MemoryStream();
        using var second = new MemoryStream();
        var sources = new[] { ("Mappings.cs", ThemeFixture.Mappings), ("Provider.cs", ThemeFixture.Provider) };
        var ct = TestContext.Current.CancellationToken;
        ExtractionHarness.CreateCompilation(sources, "Fixture.Provider.One").Emit(first, cancellationToken: ct).Success.ShouldBeTrue();
        ExtractionHarness.CreateCompilation(sources, "Fixture.Provider.Two").Emit(second, cancellationToken: ct).Success.ShouldBeTrue();
        var compilation = ExtractionHarness.CreateCompilation([], references:
            [MetadataReference.CreateFromImage(first.ToArray()), MetadataReference.CreateFromImage(second.ToArray())]);
        var context = new KnowledgeContext(compilation, new(), [], ct);
        context.Theme.Providers.Select(provider => provider.Type("SemanticPartAttribute")!.ContainingAssembly.Name)
            .ShouldBe(["Fixture.Provider.One", "Fixture.Provider.Two"]);
        ThemeDiagnostics(context).ShouldBeEmpty();
    }

    [Fact]
    public void InvalidReferencedMappingIdentifiesItsAssembly()
    {
        using var stream = new MemoryStream();
        var source = ThemeFixture.Mappings.Replace("ContractVersion\", \"1\"", "ContractVersion\", \"9\"", StringComparison.Ordinal);
        var definition = ExtractionHarness.CreateCompilation([("Mappings.cs", source), ("Provider.cs", ThemeFixture.Provider)], "Fixture.InvalidProvider");
        var ct = TestContext.Current.CancellationToken;
        definition.Emit(stream, cancellationToken: ct).Success.ShouldBeTrue();
        var compilation = ExtractionHarness.CreateCompilation([], references: [MetadataReference.CreateFromImage(stream.ToArray())]);
        var context = new KnowledgeContext(compilation, new(), [], ct);
        var diagnostic = ThemeDiagnostics(context).Single();
        diagnostic.Id.ShouldBe("ATOMUIAGENT013");
        diagnostic.Location.ShouldBe(Location.None);
        diagnostic.GetMessage().ShouldContain("Fixture.InvalidProvider");
    }

    [Fact]
    public void PlatformTemplateStillWorksWithoutThemeRoles()
    {
        var context = Build(mappings: "", theme: ThemeFixture.Theme);
        ThemeDiagnostics(context).ShouldBeEmpty();
        var component = KnowledgeExtractor.Extract(context).Components.Single();
        component.SemanticParts.ShouldBeEmpty();
        component.ControlTokens.ShouldBeNull();
        component.Properties.Single(p => p.Name == "Accent").Defaults.Select(d => d.Source).ShouldBe(["register"]);
        component.AbstractTemplate!.Root.Name.ShouldBe("PART_Frame");
    }

    [Theory]
    [InlineData(16, false)]
    [InlineData(17, true)]
    public void TemplateDepthLimitMarksTheNearestRetainedNode(int depth, bool truncated)
    {
        var tree = string.Concat(Enumerable.Repeat("<Border>", depth - 1)) + "<Border/>"
            + string.Concat(Enumerable.Repeat("</Border>", depth - 1));
        var component = KnowledgeExtractor.Extract(Build(theme: TemplateWith(tree))).Components.Single();
        var nodes = Nodes(component.AbstractTemplate!.Root).ToArray();
        nodes.Length.ShouldBe(16);
        nodes.Last().Truncated.ShouldBe(truncated);
        nodes[0].Stability.ShouldBeNull();
    }

    [Theory]
    [InlineData(255, false)]
    [InlineData(256, true)]
    public void TemplateNodeLimitKeepsSourceOrder(int children, bool truncated)
    {
        var tree = "<StackPanel>" + string.Concat(Enumerable.Range(0, children).Select(i => $"<Border Name=\"Child{i}\"/>")) + "</StackPanel>";
        var component = KnowledgeExtractor.Extract(Build(theme: TemplateWith(tree))).Components.Single();
        var root = component.AbstractTemplate!.Root;
        Nodes(root).Count().ShouldBe(256);
        root.Children.Last().Name.ShouldBe("Child254");
        root.Truncated.ShouldBe(truncated);
    }

    [Fact]
    public void RejectsAmbiguousDefaultThemesAndIgnoresNamedVariants()
    {
        var variant = ThemeFixture.Theme.Replace("{x:Type f:First}", "CustomTheme");
        KnowledgeExtractor.Extract(Build(theme: variant)).Components.Single().AbstractTemplate.ShouldBeNull();
        var context = Build(theme: $"<ResourceDictionary xmlns=\"{ThemeFixture.AvaloniaUri}\">{ThemeFixture.Theme}{ThemeFixture.Theme}</ResourceDictionary>");
        var failure = Should.Throw<InvalidDataException>(() => KnowledgeExtractor.Extract(context));
        failure.Message.ShouldContain("Multiple default ControlThemes");
        failure.Message.ShouldContain("Themes/First.axaml");
    }

    [Fact]
    public void MalformedAxamlReportsItsFileAndLine()
    {
        var context = Build(theme: "<ControlTheme>\n<Setter></ControlTheme>");
        Should.Throw<InvalidDataException>(() => KnowledgeExtractor.Extract(context)).Message
            .ShouldContain("Themes/First.axaml(2,");
    }

    private static KnowledgeContext Build(string? mappings = null, string? provider = null, string? generated = null,
        IEnumerable<MetadataReference>? references = null, string? theme = null)
    {
        var compilation = ExtractionHarness.CreateCompilation([
            ("Properties/LLMsExports.cs", ThemeFixture.Exports + "\n" + (mappings ?? ThemeFixture.Mappings)),
            ("Provider.cs", provider ?? ThemeFixture.Provider), ("Controls.cs", ThemeFixture.Controls),
            ("FixtureGenerator.g.cs", generated ?? ThemeFixture.Generated),
        ], references: references);
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        return new KnowledgeContext(compilation, new KnowledgeOptions(), [], themeFiles: theme is null ? [] : [new ThemeSource("Themes/First.axaml", theme)]);
    }

    private static Diagnostic[] ThemeDiagnostics(KnowledgeContext context)
        => RuleRunner.Check(context).Where(d => string.CompareOrdinal(d.Id, "ATOMUIAGENT013") >= 0).ToArray();

    private static string TemplateWith(string nodes)
        => ThemeFixture.Theme.Replace("<Border x:Name=\"PART_Frame\"><ContentPresenter Name=\"PART_Inner\"/></Border>", nodes);

    private static IEnumerable<TemplateNodeKnowledge> Nodes(TemplateNodeKnowledge node)
        => new[] { node }.Concat(node.Children.SelectMany(Nodes));
}
