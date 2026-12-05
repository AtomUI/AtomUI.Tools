using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using AtomUI.Tools.Agent.Docs.Extract;
using AtomUI.Tools.Agent.Knowledge;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed class ExtractCommandTests
{
    [Fact]
    public async Task ExtractsRealProjectsRepeatablyAndPreservesOutputOnRuleFailure()
    {
        using var fixture = new ExtractionFixture();
        await fixture.PrepareAsync();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var cancellation = TestContext.Current.CancellationToken;

        fixture.WriteConfig(solution: true);
        var ordinary = await fixture.Dotnet("build", fixture.First, "-c", "Release", "--no-restore");
        ordinary.ShouldNotContain("ATOMUIAGENT");
        using (var pe = new PEReader(File.OpenRead(Path.Combine(fixture.Root, "First", "bin", "Release", "net10.0", "Fixture.First.dll"))))
        {
            var metadata = pe.GetMetadataReader();
            metadata.AssemblyReferences.Select(metadata.GetAssemblyReference).Select(r => metadata.GetString(r.Name))
                .ShouldNotContain("AtomUI.Tools.Agent.Annotations");
            metadata.TypeDefinitions.Select(metadata.GetTypeDefinition).Select(t => metadata.GetString(t.Name))
                .ShouldNotContain("AtomUIAgentKnowledgeManifest");
        }

        (await ExtractCommand.RunAsync([fixture.Root], output, error, cancellation)).ShouldBe(0, error.ToString());
        var firstPath = Path.Combine(fixture.Output, "Fixture.First.knowledge.json");
        var secondPath = Path.Combine(fixture.Output, "Fixture.Second.knowledge.json");
        var firstJson = File.ReadAllText(firstPath);
        var secondJson = File.ReadAllText(secondPath);
        var first = KnowledgeJsonReader.Read(firstJson);
        first.Assembly.PackageId.ShouldBe("Fixture.Packages.First");
        first.Assembly.Version.ShouldBe("2.0.0-preview.2");
        first.Xmlns.Single(x => x.Uri == "urn:fixture").ClrNamespaces.ShouldBe(["Fixture.Generated"]);
        first.Components.Single().Properties.Single(p => p.Name == "Content").Summary.ShouldNotBeNullOrWhiteSpace();
        KnowledgeJsonReader.Read(secondJson).Dependencies.ShouldContain(d =>
            d.PackageId == "Fixture.Packages.First" && d.Version == "2.0.0-preview.2");
        (await ExtractCommand.RunAsync([fixture.Root, "--project", "First/First.csproj"], output, error, cancellation)).ShouldBe(0);
        File.ReadAllText(firstPath).ShouldBe(firstJson);
        File.ReadAllText(secondPath).ShouldBe(secondJson);

        fixture.MakeSecondUndocumented();
        fixture.WriteConfig(error: true);
        (await ExtractCommand.RunAsync([fixture.Root], output, error, cancellation)).ShouldBe(1);
        error.ToString().ShouldContain("error ATOMUIAGENT001");
        File.ReadAllText(firstPath).ShouldBe(firstJson);
        File.ReadAllText(secondPath).ShouldBe(secondJson);

        fixture.WriteConfig();
        (await ExtractCommand.RunAsync([fixture.Root], output, error, cancellation)).ShouldBe(0);
        KnowledgeJsonReader.Read(File.ReadAllText(secondPath)).Components.Single().Properties.ShouldContain(p => p.Name == "Undocumented");
    }

    [Fact]
    public async Task LoadsAPluginProjectWithoutAddingItToTheProduct()
    {
        using var fixture = new ExtractionFixture();
        await fixture.PrepareAsync();
        fixture.PreparePlugin();
        fixture.WriteConfig(plugin: true);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var cancellation = TestContext.Current.CancellationToken;
        var args = new[] { fixture.Root, "--project", "First/First.csproj" };
        var missing = await Should.ThrowAsync<InvalidDataException>(() => ExtractCommand.RunAsync(args, output, error, cancellation));
        missing.Message.ShouldContain("Build the extraction plugin");

        await fixture.BuildPluginAsync();
        (await ExtractCommand.RunAsync(args, output, error, cancellation)).ShouldBe(0, error.ToString());
        var manifest = KnowledgeJsonReader.Read(File.ReadAllText(Path.Combine(fixture.Output, "Fixture.First.knowledge.json")));
        manifest.Components.Single().Id.ShouldBe("T:Fixture.First");
        manifest.ExtensionDescriptors.Single().Namespace.ShouldBe("fixture.extra");
        manifest.Extensions.Single().Fields.Single().Values.ShouldBe(["true"]);
        manifest.Dependencies.ShouldNotContain(d => d.PackageId == "Plugin");
        File.ReadAllText(fixture.First).ShouldNotContain("Plugin");
    }

    [Fact]
    public async Task ReportsBrokenProjectWithItsPath()
    {
        using var fixture = new ExtractionFixture();
        await fixture.PrepareAsync();
        File.WriteAllText(fixture.First, "<Project><not-closed>");
        using var output = new StringWriter();
        var exception = await Should.ThrowAsync<InvalidDataException>(() => ExtractCommand.RunAsync(
            [fixture.Root, "--project", fixture.First], output, TextWriter.Null, TestContext.Current.CancellationToken));
        exception.Message.ShouldContain(fixture.First);
        Directory.Exists(fixture.Output).ShouldBeFalse();
    }

    [Fact]
    public async Task MultiTargetProjectRequiresAnExplicitFramework()
    {
        using var fixture = new ExtractionFixture();
        await fixture.PrepareAsync();
        File.WriteAllText(fixture.First, File.ReadAllText(fixture.First)
            .Replace("<TargetFramework>net10.0</TargetFramework>", "<TargetFrameworks>net10.0;net9.0</TargetFrameworks>"));
        using var loader = await ProjectLoader.CreateAsync(fixture.Root, null, TestContext.Current.CancellationToken);
        var exception = await Should.ThrowAsync<InvalidDataException>(() => loader.LoadAsync([fixture.First], TestContext.Current.CancellationToken));
        exception.Message.ShouldContain("requires a target framework");
        exception.Message.ShouldContain("net10.0;net9.0");
    }

    [Fact]
    public void RestoresPreviousManifestOnWriteFailureAndAllowsRetry()
    {
        using var fixture = new ExtractionFixture();
        Directory.CreateDirectory(fixture.Output);
        var first = Path.Combine(fixture.Output, "A.knowledge.json");
        var conflict = Path.Combine(fixture.Output, "B.knowledge.json");
        File.WriteAllText(first, "original");
        Directory.CreateDirectory(conflict);
        File.WriteAllText(Path.Combine(fixture.Output, "unrelated.txt"), "keep");
        var manifests = new Dictionary<string, string> { ["A.knowledge.json"] = "new", ["B.knowledge.json"] = "new B" };

        Should.Throw<IOException>(() => KnowledgeOutput.Write(Path.GetDirectoryName(fixture.Output)!, manifests, replaceAll: true));
        File.ReadAllText(first).ShouldBe("original");
        File.ReadAllText(Path.Combine(fixture.Output, "unrelated.txt")).ShouldBe("keep");
        Directory.Delete(conflict);
        KnowledgeOutput.Write(Path.GetDirectoryName(fixture.Output)!, manifests, replaceAll: true);
        File.ReadAllText(first).ShouldBe("new");
        File.ReadAllText(conflict).ShouldBe("new B");
    }
}
