using System.Diagnostics;
using System.Text.Json;
using AtomUI.Tools.Agent.Docs.Input;
using AtomUI.Tools.Agent.Docs.Tokens;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using Fixture = AtomUI.Tools.Agent.Docs.Tests.PublicationTests.Fixture;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed class TokenPipelineTests(ITestOutputHelper output)
{
    private const string First = "Fixture.Product.First";
    private const string Second = "Fixture.Product.Second";
    private const string V1 = "2.0.0-preview.2";
    private const string V2 = "2.0.0-preview.3";

    [Fact]
    public async Task RealBuildProvenanceAndTwoProductPipeline()
    {
        using var fixture = new Fixture();
        await fixture.Source.PrepareAsync(withTheme: true);
        var root = fixture.Source.Root;
        const string selectedFirst = "Fixture.First";
        var work = fixture.Path(".agent-docs");
        File.WriteAllText(fixture.Path(".gitignore"), "bin/\nobj/\n.agent-docs/\n");
        Edit(fixture.Source.First, text => text.Replace("<TargetFramework>net10.0</TargetFramework>",
            "<TargetFrameworks>net10.0;net9.0</TargetFrameworks>", StringComparison.Ordinal));
        File.WriteAllText(fixture.Path("First/Themes/First.axaml"), """
            <ResourceDictionary xmlns="https://github.com/avaloniaui"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                                xmlns:f="using:Fixture">
              <ControlTheme x:Key="{x:Type f:First}" TargetType="f:First">
                <Setter Property="Accent" Value="4"/>
              </ControlTheme>
            </ResourceDictionary>
            """);
        // The first project's alternate target is built once for the TFM mismatch and then reused as evidence.
        await fixture.Source.Dotnet("restore", fixture.Source.Second, "--ignore-failed-sources", "-p:NuGetAudit=false");
        File.AppendAllText(fixture.Path("Second/Second.cs"), """

            [Theme.SharedTokens]
            public class OtherSharedTokens : Theme.TokenRoot
            {
                [Theme.TokenLayer(Theme.Layer.Seed)] public int Primary { get; set; }
            }
            """);
        WriteProvider("First", "LocalCore", CoreValues("3"));
        WriteProvider("Second", "LocalDesign", DesignValues("7"));
        var firstSource = fixture.Detached(root, "m6-original");
        var mainRelease = fixture.Path(".agent-docs/release-original.json");
        var alternate = fixture.Path(".agent-docs/tfm");
        var debug = fixture.Path(".agent-docs/debug");
        await fixture.Ok("extract", root, "--project", "First/First.csproj", "--target-framework", "net9.0", "--work-dir", alternate);
        await fixture.Ok("tokens", "capture", root, "--work-dir", alternate, "--product", First);
        var alternatePath = TokenEvidence.BuildPath(alternate);
        Assert.Equal("net9.0", Assert.Single(TokenEvidence.Read<TokenBuildReceipt>(alternatePath).Assemblies).Framework);
        await fixture.Ok("extract", root, "--project", "First/First.csproj", "--configuration", "Debug", "--work-dir", debug);
        await fixture.Ok("tokens", "capture", root, "--work-dir", debug, "--product", First);
        var debugPath = TokenEvidence.BuildPath(debug);
        Assert.Equal("Debug", Assert.Single(TokenEvidence.Read<TokenBuildReceipt>(debugPath).Assemblies).Configuration);

        await fixture.Ok("extract", root);
        await ExpectFailure("TFM mismatch", "tokens", root, "--product", First, "--build-receipt", alternatePath);
        await ExpectFailure("configuration mismatch", "tokens", root, "--product", First, "--build-receipt", debugPath);
        Assert.False(File.Exists(TokenEvidence.SnapshotPath(work, First)));
        await fixture.Ok("tokens", "capture", root, "--build-receipt", mainRelease);
        var archived = TokenEvidence.Read<TokenBuildReceipt>(mainRelease);
        var oldDll = File.ReadAllBytes(archived.Assemblies.Single(a => a.Name == selectedFirst).Target.Path);

        WriteProvider("First", "LocalCore", CoreValues("4"));
        var amendedSource = fixture.Detached(root, "m6-current-same-product-version");
        Assert.NotEqual(firstSource, amendedSource);
        await fixture.Ok("extract", root);
        await ExpectFailure("build source commit", "tokens", root, "--build-receipt", mainRelease);
        await fixture.Ok("tokens", "capture", root);
        var captured = TokenEvidence.Read<TokenBuildReceipt>(TokenEvidence.BuildPath(work));
        var selected = captured.Assemblies.Single(a => a.Name == selectedFirst);
        var newDll = File.ReadAllBytes(selected.Target.Path);
        Assert.NotEqual(TokenEvidence.Hash(oldDll), TokenEvidence.Hash(newDll));
        File.WriteAllBytes(selected.Target.Path, oldDll);
        await ExpectFailure("evidence hash mismatch", "tokens", root);
        File.WriteAllBytes(selected.Target.Path, newDll);

        var calculated = await fixture.Ok("tokens", root);
        Assert.Contains("worker", calculated.Error, StringComparison.Ordinal);
        output.WriteLine(calculated.Error);
        var firstPath = TokenEvidence.SnapshotPath(work, First);
        var secondPath = TokenEvidence.SnapshotPath(work, Second);
        var first = File.ReadAllBytes(firstPath);
        var second = File.ReadAllBytes(secondPath);
        Assert.Contains("LocalDesign::Export", TokenEvidence.Read<SnapshotReceipt>(TokenEvidence.ReceiptPath(work, Second)).Provider);
        Assert.Equal("4", Primary(first));
        Assert.Equal("7", Primary(second));
        await fixture.Ok("tokens", root);
        Assert.Equal(first, File.ReadAllBytes(firstPath));
        Assert.Equal(second, File.ReadAllBytes(secondPath));
        await fixture.Ok("tokens", root, "--product", First);
        Assert.Equal(second, File.ReadAllBytes(secondPath));
        output.WriteLine($"TFM mismatch: actual net9.0 vs net10.0; configuration mismatch: actual Debug vs Release.");
        output.WriteLine($"Old DLL {TokenEvidence.Hash(oldDll)}, current DLL {TokenEvidence.Hash(newDll)} ({firstSource} → {amendedSource}).");
        output.WriteLine($"{First} (two runs): {TokenEvidence.Hash(first)}");
        output.WriteLine($"{Second} (two runs): {TokenEvidence.Hash(second)}");
        if (Environment.GetEnvironmentVariable("ATOMUI_M6_EVIDENCE") is { Length: > 0 } evidence)
        {
            Directory.CreateDirectory(evidence);
            File.WriteAllBytes(Path.Combine(evidence, First + ".token-values.json"), first);
            File.WriteAllBytes(Path.Combine(evidence, Second + ".token-values.json"), second);
            File.Copy(TokenEvidence.ReceiptPath(work, First), Path.Combine(evidence, First + ".receipt.json"), overwrite: true);
            File.Copy(TokenEvidence.ReceiptPath(work, Second), Path.Combine(evidence, Second + ".receipt.json"), overwrite: true);
        }
        if (Environment.GetEnvironmentVariable("ATOMUI_M6_INSTALLED_TOOL") is { Length: > 0 } installed)
        {
            var start = new ProcessStartInfo(installed) { WorkingDirectory = root, UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add("tokens");
            start.ArgumentList.Add(root);
            using var process = Process.Start(start)!;
            var stdout = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            var stderr = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.True(process.ExitCode == 0, await stdout + await stderr);
            Assert.Contains("Token worker", await stderr, StringComparison.Ordinal);
            Assert.Equal(first, File.ReadAllBytes(firstPath));
            Assert.Equal(second, File.ReadAllBytes(secondPath));
            output.WriteLine("Installed dotnet tool launched both real providers and generated identical snapshots.");
        }
        var providerConfig = AgentConfigReader.Read(root);
        var secondRuntime = TokenRuntime.Resolve([captured.Assemblies.Single(a => a.Name == "Fixture.Second")]);
        var lookup = secondRuntime.Assemblies;
        Assert.Contains("LocalDesign::Export", ProviderLocator.Find(Second, secondRuntime, providerConfig, TextWriter.Null)!.Display);
        var onlyReferences = secondRuntime with { Assemblies = lookup.Select(a => a with { ProductOutput = false }).ToArray() };
        Assert.Contains("Ambiguous dependency", Assert.Throws<InvalidDataException>(() =>
            ProviderLocator.Find(Second, onlyReferences, providerConfig, TextWriter.Null)).Message);
        var onlyLocal = secondRuntime with { Assemblies = lookup.Select(a => a with { ProductOutput = true }).ToArray() };
        Assert.Contains("Ambiguous product", Assert.Throws<InvalidDataException>(() =>
            ProviderLocator.Find(Second, onlyLocal, providerConfig, TextWriter.Null)).Message);
        var fallback = secondRuntime with { Assemblies = lookup.Where(a => a.Metadata.Name.Name != "Fixture.Second").ToArray() };
        Assert.Contains("LocalCore::Export", ProviderLocator.Find(Second, fallback, providerConfig, TextWriter.Null)!.Display);
        using (var messages = new StringWriter())
        {
            var unsupported = ChangeMapping(fallback, TokenMetadata.VersionKey, "9");
            Assert.Null(ProviderLocator.Find(Second, unsupported, providerConfig, messages));
            Assert.Contains("warning ATOMUIAGENT013", messages.ToString(), StringComparison.Ordinal);
            var error = providerConfig with { RuleSeverity = new(StringComparer.Ordinal)
                { ["ATOMUIAGENT013"] = Microsoft.CodeAnalysis.DiagnosticSeverity.Error } };
            Assert.Throws<InvalidDataException>(() => ProviderLocator.Find(Second, unsupported, error, TextWriter.Null));
            Assert.Null(ProviderLocator.Find(Second, ChangeMapping(fallback, TokenMetadata.ProviderKey, "Fixture.Theme.TokenRoot::get_RootOnly"),
                providerConfig, messages));
            Assert.Contains("warning ATOMUIAGENT014", messages.ToString(), StringComparison.Ordinal);
        }

        static TokenRuntime ChangeMapping(TokenRuntime context, string key, string value) => context with
        {
            Assemblies = context.Assemblies.Select(a => a with
            {
                Metadata = a.Metadata with { Theme = a.Metadata.Theme.Select(m => m.Key == key ? new(key, value) : m).ToList() }
            }).ToArray()
        };

        var firstRuntime = TokenRuntime.Resolve([selected]);
        var firstProvider = ProviderLocator.Find(First, firstRuntime, providerConfig, TextWriter.Null)!;
        var timeout = await Assert.ThrowsAsync<InvalidDataException>(() => TokenWorker.RunAsync(root, First,
            firstProvider with { Method = "Slow" }, firstRuntime, TextWriter.Null, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(2)));
        Assert.Contains("timed out", timeout.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(fixture.Path(".agent-docs/slow-started")));
        output.WriteLine("Real child entered the slow provider; timeout terminated the child without installing artifacts.");

        await fixture.Ok("bundle", root);
        using var libraryFixture = new Fixture();
        var library = libraryFixture.Path("token-library");
        await fixture.Ok("run", library, root);
        await fixture.Ok("verify", root, library);
        CheckLibrary(V1);
        var before = fixture.Tree(library);

        Bump(fixture.Source.First);
        Bump(fixture.Source.Second);
        WriteProvider("Second", "LocalDesign", "{ malformed snapshot");
        fixture.Detached(root, "m5-13-runtime-failure");
        await fixture.Ok("extract", root);
        await fixture.Ok("tokens", "capture", root);
        await ExpectFailure("Invalid Token snapshot for '" + Second, "run", library, root);
        Assert.Equal(before, fixture.Tree(library));
        await ExpectFailure("Invalid Token snapshot for '" + Second, "tokens", root);
        Assert.Equal(first, File.ReadAllBytes(firstPath));
        Assert.Equal(second, File.ReadAllBytes(secondPath));
        output.WriteLine("M5-13: second worker returned malformed JSON; published library and existing snapshots retained.");

        WriteProvider("Second", "LocalDesign", DesignValues("7"));
        fixture.Detached(root, "m5-13-retry");
        await fixture.Ok("extract", root);
        await fixture.Ok("tokens", "capture", root);
        await fixture.Ok("tokens", root);
        await fixture.Ok("run", library, root);
        await fixture.Ok("verify", root, library);
        CheckLibrary(V2);
        var forced = fixture.Tree(library);
        await fixture.Ok("generate", root, library, "--force");
        Assert.Equal(forced, fixture.Tree(library));
        output.WriteLine("M5-13: ordinary retry published both products; original-HEAD force rebuild matched the published file hashes.");

        void CheckLibrary(string version)
        {
            var core = BundleJsonReader.Read(File.ReadAllText(Path.Combine(library, First, version, "bundle.json")));
            var design = BundleJsonReader.Read(File.ReadAllText(Path.Combine(library, Second, version, "bundle.json")));
            Assert.Equal(new[] { "light", "dark" }, core.TokenVariants.Select(v => v.Id));
            Assert.Equal("4", core.GlobalTokens.Single(t => t.Name == "Primary").Values[0].Value);
            Assert.Equal("7", design.GlobalTokens.Single(t => t.Name == "Primary").Values[0].Value);
            Assert.Equal("6", core.StandaloneControlTokens.Single().Tokens.Single().Values[0].Value);
            Assert.Equal("9", core.Components.Single(c => c.Name == "First").ControlTokens!.Tokens.Single(t => t.Name == "Spacing").Values[0].Value);
            var external = Assert.Single(design.ExternalTokenValues);
            Assert.Equal(First, external.Product);
            Assert.Equal(version, external.ProductVersion);
            Assert.Equal("11", external.Values.Single().Values[0].Value);
            var page = File.ReadAllText(Path.Combine(library, Second, version, "tokens-en.md"));
            Assert.Contains("Light", page, StringComparison.Ordinal);
            Assert.DoesNotContain("Night", page, StringComparison.Ordinal);
        }

        async Task ExpectFailure(string expected, params string[] args)
        {
            var result = await fixture.Run(args);
            Assert.NotEqual(0, result.ExitCode);
            Assert.True(result.Error.Contains(expected, StringComparison.OrdinalIgnoreCase), result.Error + "\n" + result.Output);
        }

        void WriteProvider(string name, string type, string values)
        {
            var version = name == "First" ? "" :
                """[assembly: AssemblyMetadata("AtomUIAgent.Theme.ContractVersion", "1")]""";
            var source = $$"""
                using System;
                using System.Collections.Generic;
                using System.Reflection;
                {{version}}
                [assembly: AssemblyMetadata("AtomUIAgent.Theme.TokenSnapshotProvider", "Fixture.{{type}}::Export")]

                namespace Fixture;
                public static class {{type}}
                {
                    public static string Slow(IReadOnlyList<Assembly> assemblies)
                    {
                        System.IO.File.WriteAllText(".agent-docs/slow-started", "started");
                        System.Threading.Thread.Sleep(TimeSpan.FromMinutes(1));
                        return "";
                    }

                    public static string Export(IReadOnlyList<Assembly> assemblies)
                    {
                        if (assemblies.Count != 1 || assemblies[0].GetName().Name != "Fixture.{{name}}")
                            throw new InvalidOperationException("Provider received another product's assembly.");
                        Console.WriteLine("Fixture.{{type}} PID " + Environment.ProcessId);
                        return {{SymbolDisplay.FormatLiteral(values, quote: true)}};
                    }
                }
                """;
            File.WriteAllText(fixture.Path($"{name}/TokenProvider.cs"), source);
        }

        static void Bump(string path) => Edit(path, s => s.Replace(V1, V2, StringComparison.Ordinal));
    }

    private static void Edit(string path, Func<string, string> update) => File.WriteAllText(path, update(File.ReadAllText(path)));
    private static string Primary(byte[] bytes) => TokenValuesJson.Read(TokenEvidence.Utf8.GetString(bytes)).GlobalTokens.Single().Values[0].Value;

    private static string CoreValues(string value) => Snapshot(value, new Dictionary<string, object>
    {
        ["T:Fixture.FirstToken"] = new { Spacing = new { light = "9", dark = "19" } },
        ["T:Fixture.DetachedToken"] = new { Orphan = new { light = "6" } }
    });

    private static string DesignValues(string value) => Snapshot(value, new Dictionary<string, object>
    {
        ["T:Fixture.FirstToken"] = new { Spacing = new { light = "11", dark = "21" } }
    });

    private static string Snapshot(string value, Dictionary<string, object> sets) => JsonSerializer.Serialize(new
    {
        contractVersion = 1,
        variants = new[]
        {
            new { id = "light", dimensions = new { mode = "Light" }, featured = true },
            new { id = "dark", dimensions = new { mode = "Night" }, featured = false }
        },
        globalTokens = new { Primary = new { light = value, dark = "20" } },
        controlTokens = sets
    });
}
