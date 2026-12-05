using System.Diagnostics;
using System.Security;
using System.Text.Json;
using AtomUI.Tools.Agent.Extraction;
using AtomUI.Tools.Agent.Extraction.Tests.Fixtures;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;

namespace AtomUI.Tools.Agent.Docs.Tests;

internal sealed class ExtractionFixture : IDisposable
{
    private const string GeneratorSource = """
        using Microsoft.CodeAnalysis;

        [Generator]
        public sealed class FixtureGenerator : ISourceGenerator
        {
            public void Initialize(GeneratorInitializationContext context) { }

            public void Execute(GeneratorExecutionContext context)
                => context.AddSource("PublicStyles.g.cs", __STYLES__);
        }
        """;

    private const string PlainStyles = """
        [assembly: Avalonia.Metadata.XmlnsDefinition("urn:fixture", "Fixture.Generated")]
        namespace Fixture.Generated;
        public sealed class ButtonIconStyle : Avalonia.Styling.Style { }
        """;

    public string Root { get; } = Directory.CreateTempSubdirectory("atomui-extraction-fixture-").FullName;
    public string Output => Path.Combine(Root, ".agent-docs", "knowledge");
    public string First => Path.Combine(Root, "First", "First.csproj");
    public string Second => Path.Combine(Root, "Second", "Second.csproj");
    public string Config => Path.Combine(Root, "docs", "agent", "agent.config.json");
    private string Plugin => Path.Combine(Root, "Plugin", "Plugin.csproj");

    public async Task PrepareAsync(bool withTheme = false)
    {
        File.WriteAllText(Path.Combine(Root, "global.json"), """{"sdk":{"version":"10.0.300","rollForward":"latestFeature"}}""");
        var generator = Path.Combine(Root, "FixtureGenerator.dll");
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(ISourceGenerator).Assembly.Location).Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path));
        var styles = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(withTheme ? ThemeFixture.Generated : PlainStyles, quote: true);
        var source = GeneratorSource.Replace("__STYLES__", styles, StringComparison.Ordinal);
        var emitted = CSharpCompilation.Create("FixtureGenerator", [CSharpSyntaxTree.ParseText(source)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(generator);
        emitted.Success.ShouldBeTrue(string.Join("\n", emitted.Diagnostics));
        WriteProduct("First", Reference("AtomUI.Tools.Agent.Annotations", typeof(LLMsExportAttribute).Assembly.Location)
            + $"<Analyzer Include=\"{Escape(generator)}\" />");
        WriteProduct("Second", Reference("AtomUI.Tools.Agent.Annotations", typeof(LLMsExportAttribute).Assembly.Location)
            + "<ProjectReference Include=\"../First/First.csproj\" />");
        if (withTheme)
        {
            var first = Path.Combine(Root, "First");
            File.WriteAllText(Path.Combine(first, "First.cs"), ThemeFixture.Controls);
            File.WriteAllText(Path.Combine(first, "Provider.cs"), ThemeFixture.Provider);
            File.AppendAllText(Path.Combine(first, "Properties", "LLMsExports.cs"), "\n" + ThemeFixture.Mappings);
            var themes = Directory.CreateDirectory(Path.Combine(first, "Themes"));
            File.WriteAllText(Path.Combine(themes.FullName, "First.axaml"), ThemeFixture.Theme);
        }

        WriteConfig();
        await Dotnet("restore", Second, "-p:NuGetAudit=false", "--ignore-failed-sources");
    }

    public void PreparePlugin()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Plugin)!);
        var references = Reference("AtomUI.Tools.Agent.Extraction", typeof(IKnowledgeContributor).Assembly.Location)
            + Reference("AtomUI.Tools.Agent.Knowledge", typeof(KnowledgeDocument).Assembly.Location);
        File.WriteAllText(Plugin, $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup>{references}</ItemGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(Root, "Plugin", "Extra.cs"), """
            using AtomUI.Tools.Agent.Extraction;
            using AtomUI.Tools.Agent.Knowledge;

            public sealed class Extra : IKnowledgeContributor
            {
                public string Id => "fixture.extra";

                public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
                {
                    knowledge.AddExtensionDescriptor(new ExtensionDescriptorKnowledge
                    {
                        Namespace = "fixture.extra",
                        Scope = "document",
                        Fields = { new ExtensionFieldDescriptorKnowledge { Name = "enabled", Type = "boolean" } },
                    });
                    knowledge.AddDocumentExtension(new ExtensionEntryKnowledge
                    {
                        Namespace = "fixture.extra",
                        Fields = { new ExtensionFieldValueKnowledge { Name = "enabled", Type = "boolean", Values = { "true" } } },
                    });
                }
            }
            """);
    }

    public Task<string> BuildPluginAsync() => Dotnet("build", Plugin, "-c", "Release", "-p:NuGetAudit=false");

    public void WriteConfig(bool plugin = false, bool error = false, bool solution = false)
    {
        File.WriteAllText(Path.Combine(Root, "Products.slnx"), """
            <Solution>
              <Project Path="First/First.csproj" />
              <Project Path="Second/Second.csproj" />
            </Solution>
            """);
        Directory.CreateDirectory(Path.GetDirectoryName(Config)!);
        File.WriteAllText(Config, JsonSerializer.Serialize(new
        {
            standard = 1,
            repository = "Fixture/Products",
            projects = solution ? ["Products.slnx"] : new[] { "First/First.csproj", "Second/Second.csproj" },
            targetFramework = "net10.0",
            extractionPlugins = plugin ? new[] { "Plugin/Plugin.csproj" } : [],
            ruleSeverity = error ? new Dictionary<string, string> { ["ATOMUIAGENT001"] = "error" } : [],
            products = new[] { Product("First", "first"), Product("Second", "second") },
        }));
    }

    public void MakeSecondUndocumented()
    {
        var path = Path.Combine(Root, "Second", "Second.cs");
        File.WriteAllText(path, """
            namespace Fixture;
            /// <summary>A control.</summary>
            public class Second : First
            {
                public int Undocumented { get; set; }
            }
            """);
    }

    public async Task<string> Dotnet(params string[] args)
    {
        var result = await RunDotnetAsync(args);
        result.ExitCode.ShouldBe(0, result.Output + result.Error);
        return result.Output + result.Error;
    }

    public async Task<(int ExitCode, string Output, string Error)> RunDotnetAsync(string[] args,
        CancellationToken cancellationToken = default)
    {
        var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = Root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
        };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info)!;
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return (process.ExitCode, await stdout, await stderr);
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    private static object Product(string name, string alias) => new
    {
        id = "Fixture.Product." + name, aliases = new[] { alias }, displayName = name, level = "L1", visibility = "public",
        languages = new[] { "en" }, defaultLanguage = "en", description = new { en = name },
        assemblies = new[] { "Fixture." + name }, narrativeRoot = $"docs/agent/{alias}",
    };

    private void WriteProduct(string name, string items)
    {
        var directory = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.Combine(directory, "Properties"));
        var inherited = name == "First" ? "Avalonia.Controls.ContentControl" : "First";
        File.WriteAllText(Path.Combine(directory, name + ".csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <AssemblyName>Fixture.{name}</AssemblyName>
                <PackageId>Fixture.Packages.{name}</PackageId>
                <Version>2.0.0-preview.2</Version>
              </PropertyGroup>
              <ItemGroup><PackageReference Include="Avalonia" Version="12.1.4" />{items}</ItemGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(directory, name + ".cs"), $$"""
            namespace Fixture;
            /// <summary>A fixture control.</summary>
            public class {{name}} : {{inherited}} { }
            """);
        File.WriteAllText(Path.Combine(directory, "Properties", "LLMsExports.cs"), $"""
            using AtomUI.Tools.Agent;
            [assembly: LLMsExport(typeof(Fixture.{name}), LLMsCategory.General)]
            """);
    }

    private static string Reference(string name, string path)
        => $"<Reference Include=\"{name}\"><HintPath>{Escape(path)}</HintPath></Reference>";

    private static string Escape(string value) => SecurityElement.Escape(value)!;
}
