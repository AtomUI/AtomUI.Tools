using System.Text.Json.Nodes;
using AtomUI.Tools.Agent.Docs.Extract;
using AtomUI.Tools.Agent.Docs.Input;
using AtomUI.Tools.Agent.Extraction.Tests.Fixtures;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed class ThemeExtractionTests
{
    [Fact]
    public async Task ExtractsAllThemeFactsAndEnforcesSeverityWithoutOverwritingManifests()
    {
        using var fixture = new ExtractionFixture();
        await fixture.PrepareAsync(withTheme: true);
        var ct = TestContext.Current.CancellationToken;
        var args = new[] { typeof(ExtractCommand).Assembly.Location, "extract", fixture.Root, "--project", "First/First.csproj" };
        var run = await fixture.RunDotnetAsync(args, ct);
        run.ExitCode.ShouldBe(0, run.Error);
        var path = Path.Combine(fixture.Output, "Fixture.First.knowledge.json");
        var original = File.ReadAllText(path);
        var manifest = KnowledgeJsonReader.Read(original);
        var component = manifest.Components.Single();
        component.SemanticParts.Single(part => part.Name == "icon").StyleType.ShouldBe("T:Fixture.Generated.FirstIconStyle");
        component.ControlTokens!.KindType.ShouldBe("T:Fixture.Generated.Choices");
        component.Properties.Single(p => p.Name == "Accent").Defaults.ShouldContain(d => d.TokenRef == "Choices.Spacing");
        component.AbstractTemplate!.Root.Name.ShouldBe("PART_Frame");
        manifest.StandaloneControlTokens.Single().Id.ShouldBe("T:Fixture.DetachedToken");
        manifest.GlobalTokens.Count.ShouldBe(3);
        run.Error.ShouldContain("warning ATOMUIAGENT015");

        var repeat = await fixture.RunDotnetAsync(args, ct);
        repeat.ExitCode.ShouldBe(0, repeat.Error);
        File.ReadAllText(path).ShouldBe(original);
        var declarations = Path.Combine(fixture.Root, "First", "Properties", "LLMsExports.cs");
        var unsupported = File.ReadAllText(declarations).Replace("ContractVersion\", \"1\"", "ContractVersion\", \"9\"");
        unsupported.ShouldContain("ContractVersion\", \"9\"");
        File.WriteAllText(declarations, unsupported);

        var warned = await fixture.RunDotnetAsync([.. args, "--work-dir", "warning-knowledge"], ct);
        warned.ExitCode.ShouldBe(0, warned.Error);
        var warning = KnowledgeJsonReader.Read(File.ReadAllText(Path.Combine(fixture.Root, "warning-knowledge", "knowledge", "Fixture.First.knowledge.json")));
        warning.StandaloneControlTokens.ShouldBeEmpty();
        warning.Components.Single().SemanticParts.ShouldBeEmpty();
        warning.Components.Single().ControlTokens.ShouldBeNull();
        warning.Components.Single().Properties.Single(p => p.Name == "Accent").Defaults.Select(d => d.Source).ShouldBe(["register"]);
        warning.Components.Single().AbstractTemplate.ShouldNotBeNull();
        warned.Error.ShouldContain("warning ATOMUIAGENT013");

        var config = JsonNode.Parse(File.ReadAllText(fixture.Config))!;
        config["ruleSeverity"]!["ATOMUIAGENT013"] = "error";
        File.WriteAllText(fixture.Config, config.ToJsonString());
        var failed = await fixture.RunDotnetAsync(args, ct);
        failed.ExitCode.ShouldBe(1);
        failed.Error.ShouldContain("error ATOMUIAGENT013");
        File.ReadAllText(path).ShouldBe(original);
    }

    [Fact]
    public void SelectsDefaultAndExplicitThemeGlobsPerProduct()
    {
        using var fixture = new ExtractionFixture();
        fixture.WriteConfig();
        var config = AgentConfigReader.Read(fixture.Root);
        Write("First/Themes/B.axaml");
        Write("First/Sub/Themes/A.axaml");
        Write("First/Named.axaml");
        Write("Second/Themes/Foreign.axaml");
        var projects = new[] { Project(fixture.First, "Fixture.First"), Project(fixture.Second, "Fixture.Second") };
        var first = config.Products[0];
        first.ThemeFiles.ShouldBeNull();
        ThemeFileSelection.Read(fixture.Root, first, projects).Select(f => f.Path)
            .ShouldBe(["First/Sub/Themes/A.axaml", "First/Themes/B.axaml"]);
        ThemeFileSelection.Read(fixture.Root, config.Products[1], projects).Select(f => f.Path).ShouldBe(["Second/Themes/Foreign.axaml"]);
        ThemeFileSelection.Read(fixture.Root, first with { ThemeFiles = [] }, projects).ShouldBeEmpty();
        ThemeFileSelection.Read(fixture.Root, first with { ThemeFiles = ["First/*.axaml", "First/Named.axaml"] }, projects)
            .Select(f => f.Path).ShouldBe(["First/Named.axaml"]);

        void Write(string path)
        {
            var full = Path.Combine(fixture.Root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, ThemeFixture.Theme);
        }

        static LoadedProject Project(string project, string assembly) => new(project, CSharpCompilation.Create(assembly),
            new ProjectFacts("net10.0", "", "", assembly, "", "", ""), [], []);
    }
}
