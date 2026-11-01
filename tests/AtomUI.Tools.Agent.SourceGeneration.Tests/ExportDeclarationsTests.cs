using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using AtomUI.Tools.Agent.SourceGeneration.Tests.Fixtures;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.SourceGeneration.Tests;

public class ExportDeclarationsTests
{
    private Compilation _compilation = null!;

    private ExportDeclarations Read(IEnumerable<(string Path, string Source)> sources)
    {
        _compilation = GeneratorHarness.CreateCompilation(sources);
        return ExportDeclarations.Read(_compilation, new WellKnownTypes(_compilation), TestContext.Current.CancellationToken);
    }

    private INamedTypeSymbol Type(string name)
        => _compilation.GetTypeByMetadataName("Fixture." + name) ?? throw new InvalidOperationException(name);

    private static SyntaxTree Tree(string path) => CSharpSyntaxTree.ParseText("", path: path);

    [Fact]
    public void ReadsComponentsDataTypesAndExclusions()
    {
        var d = Read(Fixture.Exports);
        d.Components.Select(c => (c.Type.Name, c.Category, c.Kind, c.Group)).ShouldBe(
        [
            ("FakeButton", "general", "control", (string?)null),
            ("FakePie", "visualization", "control", "statistical"),
            ("FakeTabItem", "navigation", "item", null),
            ("FakeTabs", "navigation", "control", null),
        ]);
        var tabs = d.FindComponent(Type("FakeTabs"))!;
        tabs.ItemData.Select(t => t.Name).ShouldBe(["IFakeTabData"]);
        (tabs.ItemsProperty, tabs.CategoryOrder).ShouldBe(("ItemsSource", 2));
        tabs.Location!.SourceTree!.FilePath.ShouldBe(Fixture.ExportsPath);
        d.FindComponent(Type("FakeDerivedButton")).ShouldBeNull();

        d.DataTypes.Select(t => t.Name).ShouldBe(["FakeOptions", "FakeTabData", "IFakeTabData"]);
        d.IsDataType(Type("FakeTabData")).ShouldBeTrue();
        d.IsDataType(Type("FakeTabDataBase")).ShouldBeFalse();
        d.IsDataType(Type("HiddenTabData")).ShouldBeFalse();

        d.IsTypeExcluded(Type("FakeInternalPanel")).ShouldBeTrue();
        d.IsTypeExcluded(Type("FakeButton")).ShouldBeFalse();
        d.ExcludedMemberNames(Type("FakeDerivedButton")).ShouldContain("Legacy");
        d.ExcludedMemberNames(Type("FakeButton")).ShouldBe(["Legacy"]);
        d.ExcludedMemberNames(Type("FakeTabs")).ShouldBeEmpty();
        d.Problems.ShouldBeEmpty();
    }

    [Fact]
    public void ConditionalAssemblyAttributesAreVisibleWithoutSymbol()
    {
        var d = Read(Fixture.Exports);
        _compilation.SyntaxTrees.First().Options.PreprocessorSymbolNames.ShouldNotContain("ATOMUI_AGENT_KNOWLEDGE");
        d.Components.Count.ShouldBe(4);
    }

    [Theory]
    [InlineData("X.Primitives", true)]
    [InlineData("X.Internal", true)]
    [InlineData("X.Primitives.Y", true)]
    [InlineData("X.Internal.Y", true)]
    [InlineData("X.PrimitivesFoo", false)]
    [InlineData("X.Controls", false)]
    public void ConventionExcludedNamespaces(string ns, bool expected)
    {
        var compilation = GeneratorHarness.CreateCompilation([("Fixture/T.cs", $"namespace {ns} {{ public class T {{ }} }}")]);
        ExportDeclarations.IsConventionExcluded(compilation.GetTypeByMetadataName(ns + ".T")!).ShouldBe(expected);
    }

    [Theory]
    [InlineData("/a/Properties/LLMsExports.cs", true)]
    [InlineData("C:\\a\\properties\\LLMsExports.CS", true)]
    [InlineData("Properties/LLMsExports.cs", true)]
    [InlineData("/a/LLMsExports.cs", false)]
    [InlineData("/a/MyProperties/LLMsExports.cs", false)]
    [InlineData("", false)]
    public void DeclarationFileDetection(string path, bool expected)
        => ExportDeclarations.IsDeclarationFile(Tree(path)).ShouldBe(expected);

    [Fact]
    public void DeclarationFileDetectionRejectsMissingTree()
        => ExportDeclarations.IsDeclarationFile(null).ShouldBeFalse();

    [Fact]
    public void CategoryIdsFollowContract()
    {
        var members = typeof(LLMsCategory).GetEnumNames();
        var d = Read(Fixture.AllCategories(members));
        d.Components.OrderBy(c => c.CategoryOrder).Select(c => (c.Type.Name, c.Category, c.CategoryOrder)).ShouldBe(
        [
            ("C0", "general", 0),
            ("C1", "layout", 1),
            ("C2", "navigation", 2),
            ("C3", "data-entry", 3),
            ("C4", "data-display", 4),
            ("C5", "feedback", 5),
            ("C6", "window", 6),
            ("C7", "visualization", 7),
            ("C8", "code", 8),
            ("C9", "ai", 9),
            ("C10", "other", 10),
        ]);
        d.Problems.ShouldBeEmpty();
    }

    [Fact]
    public void OpenGenericExportResolves()
    {
        var d = Read(Fixture.OpenGenericExport);
        var source = Type("FakeSource`1");
        d.Components.Single().Type.ShouldBe(source, SymbolEqualityComparer.Default);
        d.Components.Single().Category.ShouldBe("data-display");
        d.FindComponent(source.Construct(_compilation.GetSpecialType(SpecialType.System_Int32)))!.Type.ShouldBe(source, SymbolEqualityComparer.Default);
        d.Problems.ShouldBeEmpty();
    }

    [Fact]
    public void DuplicateExportIsDeterministic()
    {
        foreach (var generalFirst in new[] { true, false })
        {
            var d = Read(Fixture.DuplicateExport(generalFirst));
            d.Components.Select(c => (c.Type.Name, c.Category, c.Group)).ShouldBe([("FakeButton", "general", (string?)null)]);
            var problem = d.Problems.ShouldHaveSingleItem();
            (problem.DiagnosticId, problem.MessageArgument).ShouldBe(("ATOMUIAGENT011", "Fixture.FakeButton"));
            // The non-selected (Navigation) declaration carries the problem, wherever it is written.
            problem.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(generalFirst ? 4 : 3);
        }
    }

    [Fact]
    public void DuplicateExportTieBreaksByKind()
    {
        foreach (var itemFirst in new[] { true, false })
        {
            var d = Read(Fixture.DuplicateKinds(itemFirst));
            d.Components.Select(c => (c.Type.Name, c.Kind)).ShouldBe([("FakeButton", "item")]);
            var problem = d.Problems.ShouldHaveSingleItem();
            (problem.DiagnosticId, problem.MessageArgument).ShouldBe(("ATOMUIAGENT011", "Fixture.FakeButton"));
            // The Helper declaration carries the problem, wherever it is written.
            problem.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(itemFirst ? 4 : 3);
        }
    }

    [Fact]
    public void GroupProblemsAreDistinctAndBlankGroupsAreUnset()
    {
        var d = Read(Fixture.GroupProblems);
        d.Components.Select(c => (c.Type.Name, c.Group)).ShouldBe(
        [
            ("FakeButton", "Bad_Group"),
            ("FakePie", "Bad_Group"),
            ("FakeTabItem", (string?)null),
            ("FakeTabs", null),
        ]);
        // FakePie's group is both non-kebab and outside the group's first category: one 004 at its Group argument.
        d.Problems.Select(p => (p.DiagnosticId, p.MessageArgument, Text(p))).ShouldBe(
        [
            ("ATOMUIAGENT004", "Bad_Group", "Group = \"Bad_Group\""),
            ("ATOMUIAGENT004", "Bad_Group", "Group = \"Bad_Group\""),
            ("ATOMUIAGENT004", "", "Group = \"\""),
            ("ATOMUIAGENT004", " ", "Group = \" \""),
        ]);
        d.Problems.Select(p => p.Location.GetLineSpan().StartLinePosition.Line).ShouldBe([3, 4, 5, 6]);
    }

    [Fact]
    public void MemberCheckRunsOnlyWhenProblemsAreRead()
    {
        var d = Read(Fixture.InvalidExports);
        d.Components.Count.ShouldBe(4);
        d.DataTypes.Count.ShouldBe(3);
        d.ExcludedMemberNames(Type("FakeButton")).OrderBy(n => n, StringComparer.Ordinal).ShouldBe(["Legacy", "Nope"]);
        d.FindComponent(Type("FakeButton")).ShouldNotBeNull();
        d.IsTypeExcluded(Type("FakeInternalPanel")).ShouldBeTrue();
        d.ProblemsComputed.ShouldBeFalse();

        var problems = d.Problems;
        d.ProblemsComputed.ShouldBeTrue();
        d.Problems.ShouldBeSameAs(problems);
        problems.Where(p => p.DiagnosticId == "ATOMUIAGENT012").Select(p => p.MessageArgument).ShouldBe(["Fixture.FakeButton.Nope", "Fixture.FakeTabs.Missing"], ignoreOrder: true);
    }

    [Fact]
    public void ProblemsForInvalidDeclarations()
    {
        var d = Read(Fixture.InvalidExports);
        d.Problems.Select(p => (p.DiagnosticId, p.MessageArgument)).OrderBy(p => p.DiagnosticId).ThenBy(p => p.MessageArgument, StringComparer.Ordinal).ShouldBe(
        [
            ("ATOMUIAGENT004", "Bad_Group"),
            ("ATOMUIAGENT004", "shared"),
            ("ATOMUIAGENT009", "LLMsExport"),
            ("ATOMUIAGENT010", "Fixture.HiddenControl"),
            ("ATOMUIAGENT010", "Fixture.HiddenTabData"),
            ("ATOMUIAGENT010", "string"),
            ("ATOMUIAGENT011", "Fixture.FakeInternalPanel"),
            ("ATOMUIAGENT012", "Fixture.FakeButton.Nope"),
            ("ATOMUIAGENT012", "Fixture.FakeTabs.Missing"),
        ]);

        // Groups are written as declared; a declaration outside Properties/LLMsExports.cs still takes effect.
        d.Components.Select(c => (c.Type.Name, c.Group)).ShouldBe(
        [
            ("FakeButton", "Bad_Group"),
            ("FakePie", "shared"),
            ("FakeTabItem", null),
            ("FakeTabs", "shared"),
        ]);
        d.FindComponent(Type("FakeTabs"))!.ItemsProperty.ShouldBe("Missing");
        d.DataTypes.Select(t => t.Name).ShouldBe(["FakeOptions", "FakeTabData", "IFakeTabData"]);

        // Locations: the Group argument for 004, the ItemsProperty / member argument for 012, the attribute otherwise.
        Text(d.Problems.Single(p => p.MessageArgument == "Bad_Group")).ShouldBe("Group = \"Bad_Group\"");
        Text(d.Problems.Single(p => p.MessageArgument == "shared")).ShouldBe("Group = \"shared\"");
        _compilation.SyntaxTrees.Single(t => t.FilePath == Fixture.ExportsPath)
                    .GetText(TestContext.Current.CancellationToken).Lines[d.Problems.Single(p => p.MessageArgument == "shared").Location.GetLineSpan().StartLinePosition.Line]
                    .ToString().ShouldContain("FakePie");
        Text(d.Problems.Single(p => p.MessageArgument == "Fixture.FakeTabs.Missing")).ShouldBe("ItemsProperty = \"Missing\"");
        Text(d.Problems.Single(p => p.MessageArgument == "Fixture.FakeButton.Nope")).ShouldBe("\"Nope\"");
        Text(d.Problems.Single(p => p.MessageArgument == "Fixture.HiddenTabData")).ShouldBe("typeof(HiddenTabData)");
        Text(d.Problems.Single(p => p.DiagnosticId == "ATOMUIAGENT009")).ShouldStartWith("LLMsExport(typeof(FakeTabItem)");
        d.Problems.Single(p => p.DiagnosticId == "ATOMUIAGENT009").Location.SourceTree!.FilePath.ShouldBe("Fixture/Elsewhere.cs");
    }

    [Fact]
    public void ExcludedMemberNamesMatchLogicalNames()
    {
        var d = Read(Fixture.MemberExclusions);
        d.Problems.ShouldBeEmpty();   // IsCompactProperty field, ClickedEvent field, Run, Changed, inherited IsEnabled, enum member
        d.ExcludedMemberNames(Type("FakeField")).OrderBy(n => n, StringComparer.Ordinal).ShouldBe(["Changed", "ClickedEvent", "IsCompact", "IsEnabled", "Run"]);
        d.ExcludedMemberNames(Type("FakeMode")).ShouldBe(["Legacy"]);

        var types = new WellKnownTypes(_compilation);
        var field = Type("FakeField");
        ExportMemberNames.Of(field.GetMembers("IsCompactProperty").Single(), types).ShouldBe(["IsCompactProperty", "IsCompact"]);
        ExportMemberNames.Of(field.GetMembers("ClickedEvent").Single(), types).ShouldBe(["ClickedEvent", "Clicked"]);
        ExportMemberNames.Of(field.GetMembers("IsCompact").Single(), types).ShouldBeEmpty();   // internal
        ExportMemberNames.Of(Type("FakeMode").GetMembers("Legacy").Single(), types).ShouldBe(["Legacy"]);
    }

    [Fact]
    public void ExcludedMemberNamesIncludeRegisteredNames()
    {
        var d = Read(Fixture.RegisteredNameExclusions);
        d.Problems.ShouldBeEmpty();   // "Shown" and "Pinned" are only registered names
        var types = new WellKnownTypes(_compilation);
        var dialog = Type("FakeDialog");
        ExportMemberNames.Of(dialog.GetMembers("OpenedEvent").Single(), types, _compilation).ShouldBe(["OpenedEvent", "Opened", "Shown"]);
        ExportMemberNames.Of(dialog.GetMembers("IsPinnedProperty").Single(), types, _compilation).ShouldBe(["IsPinnedProperty", "IsPinned", "Pinned"]);
        ExportMemberNames.Of(dialog.GetMembers("ClosedEvent").Single(), types, _compilation).ShouldBe(["ClosedEvent", "Closed"]);
    }

    [Fact]
    public void NullArrayArgumentsAreIgnored()
    {
        var d = Read(Fixture.NullArrays);
        _compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(x => x.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        d.FindComponent(Type("FakeButton"))!.ItemData.ShouldBeEmpty();
        d.DataTypes.Select(t => t.Name).ShouldBe(["FakeOptions"]);
        d.Problems.ShouldBeEmpty();
    }

    [Fact]
    public void ComponentIsNeverADataType()
    {
        var d = Read(Fixture.ComponentAsDataType);
        d.Components.Select(c => c.Type.Name).ShouldBe(["FakeButton", "FakeDataTab", "FakeTabs"]);
        d.DataTypes.Select(t => t.Name).ShouldBe(["FakeOptions", "FakeTabData", "IFakeTabData"]);
        d.IsDataType(Type("FakeDataTab")).ShouldBeFalse();
        d.IsDataType(Type("FakeButton")).ShouldBeFalse();
        d.Problems.ShouldBeEmpty();
    }

    [Fact]
    public void KnowledgeContextReadsExportsOnce()
    {
        var compilation = GeneratorHarness.CreateCompilation(Fixture.Exports);
        var options = KnowledgeOptions.From(new GeneratorHarness.TestAnalyzerConfigOptionsProvider(new Dictionary<string, string>(), null).GlobalOptions);
        var context = new KnowledgeContext(compilation, options, [], TestContext.Current.CancellationToken);
        context.Exports.ShouldBeSameAs(context.Exports);
        context.Exports.Components.Count.ShouldBe(4);
    }

    private static string Text(DeclarationProblem problem)
        => problem.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(problem.Location.SourceSpan);
}
