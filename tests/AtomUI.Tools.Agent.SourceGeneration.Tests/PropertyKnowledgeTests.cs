using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;
using Microsoft.CodeAnalysis;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

public class PropertyKnowledgeTests
{
    private const string ReferenceDocsPath = "/ref/Avalonia.Controls.xml";
    private const string KindKey = "build_metadata.AdditionalFiles.AtomUIAgentKnowledgeKind";

    private static readonly Dictionary<string, string> EnabledOptions = new Dictionary<string, string>
    {
        ["build_property.AtomUIAgentKnowledge"] = "true",
    };

    private static GeneratorRunResult RunGenerator(
        IEnumerable<(string Path, string Source)> sources,
        IEnumerable<AdditionalText>? additionalFiles = null,
        IDictionary<string, IDictionary<string, string>>? fileOptions = null)
        => GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), sources, EnabledOptions, additionalFiles, fileOptions);

    private static KnowledgeDocument Run(IEnumerable<(string Path, string Source)> sources)
        => GeneratorHarness.ReadKnowledge(RunGenerator(sources))!;

    private static ComponentKnowledge Component(IEnumerable<(string Path, string Source)> sources, string component)
        => Run(sources).Components.Single(c => c.Name == component);

    private static PropertyKnowledge Prop(IEnumerable<(string Path, string Source)> sources, string component, string property)
        => Component(sources, component).Properties.Single(p => p.Name == property);

    private static string Json(params (string Path, string Source)[][] parts)
        => RunGenerator(parts.SelectMany(p => p)).GeneratedSources.Single().SourceText.ToString();

    private static (AdditionalText[] Files, Dictionary<string, IDictionary<string, string>> Options) ReferenceDocs(string? kind = "ReferenceDocs")
    {
        var options = new Dictionary<string, IDictionary<string, string>>();
        if (kind is not null)
        {
            options[ReferenceDocsPath] = new Dictionary<string, string> { [KindKey] = kind };
        }

        return (new AdditionalText[] { new InMemoryAdditionalText(ReferenceDocsPath, Fixture.ReferenceDocsXml) }, options);
    }

    private static string AvaloniaVersion()
    {
        var version = typeof(Avalonia.Controls.Button).Assembly.GetName().Version!;
        return $"{version.Major}.{version.Minor}.{version.Build}";
    }

    [Fact]
    public void StyledPropertyWithRegisterDefault()
    {
        var p = Prop(Fixture.Properties, "FakeButton", "IconPlacement");
        (p.Kind, p.Type, p.Access, p.Inherits).ShouldBe(("styled", "Fixture.IconPlacement", "read-write", false));
        p.Defaults.Single().ShouldSatisfyAllConditions(d => d.Source.ShouldBe("register"), d => d.Value.ShouldBe("IconPlacement.Start"));
        p.Id.ShouldBe("P:Fixture.FakeButton.IconPlacement");
        p.DeclaredBy.ShouldBe("T:Fixture.FakeButton");
        p.BindingMode.ShouldBeNull();
        p.Summary.ShouldBe("Where the icon is placed relative to the content.");
    }

    [Fact]
    public void BindingModeInheritsAndFieldSummaryFallback()
    {
        var p = Prop(Fixture.Properties, "FakeButton", "IsOpen");
        (p.BindingMode, p.Inherits, p.Type).ShouldBe(("TwoWay", true, "bool"));
        p.Defaults.ShouldBeEmpty();
        p.Summary.ShouldBe("Field docs for IsOpen.");
    }

    [Fact]
    public void RegisterDefaultIsWhitespaceNormalizedSourceText()
        => Prop(Fixture.Properties, "FakeButton", "LegacyType").Defaults.Single().Value.ShouldBe("new string('x', 3)");

    [Fact]
    public void AddOwnerResolvesSharedRegistrationAndOverride()
    {
        var p = Prop(Fixture.Properties, "FakeSpace", "SizeType");
        p.Defaults.Select(d => (d.Source, d.Value)).ShouldBe([("register", "SizeType.Middle"), ("override", "SizeType.Small")]);
        p.Id.ShouldBe("P:Fixture.FakeSpace.SizeType");
        p.DeclaredBy.ShouldBe("T:Fixture.FakeSpace");
    }

    [Fact]
    public void OverridesFromBaseStaticConstructorsAreOrderedNearestLast()
    {
        var p = Prop(Fixture.Properties, "FakeCompactSpace", "SizeType");
        p.Defaults.Select(d => (d.Source, d.Value)).ShouldBe([
            ("register", "SizeType.Middle"),
            ("override", "SizeType.Small"),
            ("override", "SizeType.Large"),
        ]);
        p.DeclaredBy.ShouldBe("T:Fixture.FakeSpace");
    }

    [Fact]
    public void AddOwnerFromMetadataAssemblyHasNoDefaults()
    {
        var p = Prop(Fixture.Properties, "FakeButton", "Foreground");
        p.Defaults.ShouldBeEmpty();
        p.DeclaredBy.ShouldStartWith("T:Avalonia.Controls.Primitives.TemplatedControl@12.1.");
        p.DeclaredBy.ShouldBe($"T:Avalonia.Controls.Primitives.TemplatedControl@{AvaloniaVersion()}");
        p.Type.ShouldBe("Avalonia.Media.IBrush?");
        p.Kind.ShouldBe("styled");
        p.Id.ShouldBe("P:Avalonia.Controls.Primitives.TemplatedControl.Foreground");
    }

    [Fact]
    public void DirectReadOnlyAttachedAndStringLiteralNames()
    {
        Prop(Fixture.Properties, "FakeList", "IsValid").Access.ShouldBe("read-only");
        var count = Prop(Fixture.Properties, "FakeList", "Count");
        (count.Kind, count.Access).ShouldBe(("direct", "read-write"));
        var tip = Prop(Fixture.Properties, "FakeTip", "Tip");
        (tip.Kind, tip.Id, tip.Type, tip.Access).ShouldBe(("attached", "F:Fixture.FakeTip.TipProperty", "string?", "read-write"));
        Prop(Fixture.Properties, "FakeTag", "Text").Kind.ShouldBe("styled");
        // Avalonia metadata: the registration is not visible; Visual.VisualParent's wrapper is internal, so the property is
        // read-only and identified by its field.
        var parent = Prop(Fixture.Properties, "FakeButton", "VisualParent");
        (parent.Kind, parent.Access, parent.Id, parent.Type).ShouldBe(("direct", "read-only", "F:Avalonia.Visual.VisualParentProperty", "Avalonia.Visual?"));
        Prop(Fixture.Properties, "FakeButton", "IsPressed").Access.ShouldBe("read-only");
        Prop(Fixture.Properties, "FakeButton", "Name").Access.ShouldBe("read-write");
    }

    [Fact]
    public void ClrPropertiesTemplatePairsContentDependsOnObsoleteIgnore()
    {
        var filter = Prop(Fixture.Properties, "FakeSelect", "Filter");
        (filter.Kind, filter.Type, filter.Access, filter.Summary).ShouldBe(("clr", "System.Func<object, bool>?", "read-write", "Filters the options."));
        Prop(Fixture.Properties, "FakeCard", "ExtraTemplate").TemplateOf.ShouldBe("P:Fixture.FakeCard.Extra");
        Prop(Fixture.Properties, "FakeCard", "TitleTemplate").TemplateOf.ShouldBeNull();
        Prop(Fixture.Properties, "FakeCard", "ContentTemplate").TemplateOf.ShouldBe("P:Avalonia.Controls.ContentControl.Content");
        Component(Fixture.Properties, "FakeCard").ContentProperty.ShouldBe("P:Fixture.FakeCard.Body");
        Prop(Fixture.Properties, "FakeCard", "Extra").DependsOn.ShouldBe(["ExtraTemplate"]);
        var old = Prop(Fixture.Properties, "FakeButton", "LegacyType");
        old.Obsolete!.Replacement.ShouldBe("Color");
        old.Obsolete.Message.ShouldBe("Use Color instead.");
        var button = Component(Fixture.Properties, "FakeButton");
        button.Properties.ShouldNotContain(x => x.Name == "InternalState");
        button.Properties.ShouldNotContain(x => x.Name == "Hidden");
        Component(Fixture.Properties, "FakeTag").ContentProperty.ShouldBeNull();
        Component(Fixture.Properties, "FakeButton").ContentProperty.ShouldBe("P:Avalonia.Controls.ContentControl.Content");
    }

    [Fact]
    public void ClrPropertyAccessAndScope()
    {
        var select = Component(Fixture.Properties, "FakeSelect");
        select.Properties.Single(p => p.Name == "Key").Access.ShouldBe("init-only");
        select.Properties.Single(p => p.Name == "Total").Access.ShouldBe("read-only");
        select.Properties.Single(p => p.Name == "Busy").Access.ShouldBe("read-only");
        select.Properties.ShouldNotContain(p => p.Name == "Shared" || p.Name == "Internal" || p.Name == "this[]" || p.Name == "Item");
        // External (Avalonia) types contribute Avalonia properties only, never plain CLR properties such as Control.ContextMenu's peers.
        select.Properties.Where(p => p.Kind == "clr").ShouldAllBe(p => p.DeclaredBy == "T:Fixture.FakeSelect");
    }

    [Fact]
    public void MembersAreOrderedByDeclaringTypeThenName()
    {
        var card = Component(Fixture.Properties, "FakeCard");
        var own = card.Properties.TakeWhile(p => p.DeclaredBy == "T:Fixture.FakeCard").Select(p => p.Name).ToList();
        own.ShouldBe(["Body", "Extra", "ExtraTemplate", "Title", "TitleTemplate"]);
        var declarers = card.Properties.Select(p => p.DeclaredBy).Distinct().ToList();
        var v = AvaloniaVersion();
        declarers.Take(3).ShouldBe(["T:Fixture.FakeCard", $"T:Avalonia.Controls.ContentControl@{v}", $"T:Avalonia.Controls.Primitives.TemplatedControl@{v}"]);
        card.Properties.Select(p => p.Name).Distinct().Count().ShouldBe(card.Properties.Count);
    }

    [Fact]
    public void PartialMembersAreOrderIndependent()
    {
        Json(Fixture.PartialA, Fixture.PartialB).ShouldBe(Json(Fixture.PartialB, Fixture.PartialA));
        var partial = Run(Fixture.PartialA.Concat(Fixture.PartialB)).Components.Single(c => c.Name == "FakePartial");
        partial.Properties.TakeWhile(p => p.DeclaredBy == "T:Fixture.FakePartial").Select(p => p.Name).ShouldBe(["Alpha", "Bravo", "Mike", "Zeta"]);
        partial.Properties.Single(p => p.Name == "Zeta").Defaults.Select(d => (d.Source, d.Value)).ShouldBe([("register", "3"), ("override", "7")]);
    }

    [Fact]
    public void ObsoleteParserExtractsReplacement()
    {
        var compilation = GeneratorHarness.CreateCompilation([("Fixture/Obsolete.cs", """
            using System;

            public class Holder
            {
                [Obsolete("Use Color instead.")] public int A { get; set; }
                [Obsolete("Removed in 7.0.0; use T:Fixture.NewThing instead.")] public int B { get; set; }
                [Obsolete("Old.")] public int C { get; set; }
                [Obsolete] public int D { get; set; }
            }
            """)]);
        var holder = compilation.GetTypeByMetadataName("Holder")!;
        ObsoleteKnowledge Parse(string name) => ObsoleteParser.Parse(holder.GetMembers(name).Single().GetAttributes().Single());
        (Parse("A").Message, Parse("A").Replacement).ShouldBe(("Use Color instead.", "Color"));
        Parse("B").Replacement.ShouldBe("T:Fixture.NewThing");
        (Parse("C").Message, Parse("C").Replacement).ShouldBe(("Old.", (string?)null));
        (Parse("D").Message, Parse("D").Replacement).ShouldBe(("", (string?)null));
    }

    [Fact]
    public void InheritedAvaloniaSummaryComesFromReferenceDocs()
    {
        var (files, options) = ReferenceDocs();
        var button = GeneratorHarness.ReadKnowledge(RunGenerator(Fixture.PropertyDocs, files, options))!
                                     .Components.Single(c => c.Name == "FakeDocButton");
        button.Properties.Single(p => p.Name == "Foreground").Summary.ShouldBe("Gets or sets the IBrush used to draw text.");
        button.Properties.Single(p => p.Name == "Padding").Summary.ShouldBe("Gets or sets the IBrush used to draw text.");
        button.Properties.Single(p => p.Name == "CornerRadius").Summary.ShouldBeNull();
    }

    [Fact]
    public void InheritedAvaloniaSummaryIsOmittedWithoutReferenceDocs()
    {
        Component(Fixture.PropertyDocs, "FakeDocButton").Properties.Single(p => p.Name == "Foreground").Summary.ShouldBeNull();
        var (files, _) = ReferenceDocs(kind: null);
        GeneratorHarness.ReadKnowledge(RunGenerator(Fixture.PropertyDocs, files))!
                        .Components.Single(c => c.Name == "FakeDocButton")
                        .Properties.Single(p => p.Name == "Foreground").Summary.ShouldBeNull();
    }

    [Fact]
    public void InheritdocOnSourceMembersResolves()
    {
        var doc = Component(Fixture.PropertyDocs, "FakeDoc");
        string? Summary(string name) => doc.Properties.Single(p => p.Name == name).Summary;
        Summary("Caption").ShouldBe("Base docs.");
        Summary("Note").ShouldBe("Interface docs.");
        Summary("Pointer").ShouldBe("Cref target docs.");
        Summary("Loop").ShouldBeNull();
        Summary("Orphan").ShouldBeNull();
    }

    [Fact]
    public void UnresolvedSymbolsAreSkippedWithoutFailing()
    {
        var result = RunGenerator(Fixture.Unresolved);
        result.Exception.ShouldBeNull();
        var knowledge = GeneratorHarness.ReadKnowledge(result)!;
        var broken = knowledge.Components.Single(c => c.Name == "FakeBroken");
        broken.Properties.ShouldContain(p => p.Name == "Good");
        broken.Properties.ShouldNotContain(p => p.Name == "Bad" || p.Name == "Items");
        knowledge.Components.Single(c => c.Name == "FakeOrphan").Properties.Select(p => p.Name).ShouldBe(["Value"]);
    }

    [Fact]
    public void SymbolIdsTryOfRejectsErrorSymbols()
    {
        var compilation = GeneratorHarness.CreateCompilation(Fixture.Unresolved);
        var orphan = compilation.GetTypeByMetadataName("Fixture.FakeOrphan")!;
        SymbolIds.TryOf(orphan.BaseType!, compilation, out _).ShouldBeFalse();
        SymbolIds.TryOf(orphan, compilation, out var id).ShouldBeTrue();
        id.ShouldBe("T:Fixture.FakeOrphan");
    }
}
