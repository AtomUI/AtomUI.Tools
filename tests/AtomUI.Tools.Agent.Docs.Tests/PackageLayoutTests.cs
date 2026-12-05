using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed class PackageLayoutTests
{
    private static readonly string[] AgentPackages =
    [
        "AtomUI.Tools.Agent.Annotations", "AtomUI.Tools.Agent.Docs", "AtomUI.Tools.Agent.Extraction", "AtomUI.Tools.Agent.Knowledge",
    ];

    [Fact]
    public async Task CandidatePackagesContainNoOldProductCompilerAssets()
    {
        var custom = Environment.GetEnvironmentVariable("ATOMUI_AGENT_PACKAGE_CHECK");
        var temporary = custom is null ? Directory.CreateTempSubdirectory("atomui-package-check-") : null;
        var packages = custom ?? temporary!.FullName;
        try
        {
            if (temporary is not null)
            {
                await PackAsync(packages);
            }

            var ids = new List<string>();
            foreach (var path in Directory.EnumerateFiles(packages, "*.nupkg"))
            {
                using var zip = ZipFile.OpenRead(path);
                var names = zip.Entries.Select(e => e.FullName).ToArray();
                var nuspec = names.Single(name => name.EndsWith(".nuspec", StringComparison.Ordinal));
                var id = nuspec[..^".nuspec".Length];
                ids.Add(id);
                names.ShouldNotContain(name => name.StartsWith("analyzers/", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("build/", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("buildTransitive/", StringComparison.OrdinalIgnoreCase));
                if (id == "AtomUI.Tools.Agent.Annotations")
                {
                    names.Where(name => name.EndsWith(".dll", StringComparison.Ordinal))
                        .ShouldBe(["lib/netstandard2.0/AtomUI.Tools.Agent.Annotations.dll"]);
                }
                else if (id == "AtomUI.Tools.Agent.Docs")
                {
                    names.ShouldContain(name => name.EndsWith("/BuildHost-netcore/Microsoft.CodeAnalysis.Workspaces.MSBuild.BuildHost.dll", StringComparison.Ordinal));
                    names.ShouldContain(name => name.EndsWith("/DotnetToolSettings.xml", StringComparison.Ordinal));
                    using var settings = zip.Entries.Single(e => e.Name == "DotnetToolSettings.xml").Open();
                    using var reader = new StreamReader(settings);
                    (await reader.ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldContain("Name=\"atomui-agent-docs\"");
                }
                else if (id is "AtomUI.Tools.Agent.Extraction" or "AtomUI.Tools.Agent.Knowledge")
                {
                    names.ShouldContain($"lib/net10.0/{id}.dll");
                    names.ShouldNotContain(name => name.StartsWith("lib/netstandard", StringComparison.Ordinal));
                }
            }

            ids.Order(StringComparer.Ordinal).ShouldBe(AgentPackages);
        }
        finally
        {
            temporary?.Delete(recursive: true);
        }
    }

    private static async Task PackAsync(string output)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "AtomUI.Tools.slnx")))
        {
            directory = directory.Parent ?? throw new InvalidOperationException("Cannot locate the solution.");
        }

        var configuration = typeof(PackageLayoutTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "Debug";
        foreach (var id in AgentPackages)
        {
            var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
            {
                WorkingDirectory = directory.FullName, RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false,
            };
            var project = Path.Combine("src", id, id + ".csproj");
            foreach (var argument in new[] { "pack", project, "-c", configuration, "--no-build", "--no-restore", "-o", output })
            {
                info.ArgumentList.Add(argument);
            }

            using var process = Process.Start(info)!;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            process.ExitCode.ShouldBe(0, await stdout + await stderr);
        }
    }
}
