using System.Diagnostics;
using System.Text.Json;
using Microsoft.Build.Locator;

namespace AtomUI.Tools.Agent.Docs.Extract;

internal sealed record DotnetSdk(string Root, string Version, string Path)
{
    private static readonly object Registration = new();
    private static string? _registeredPath;

    public static async Task<DotnetSdk> DiscoverAsync(string root, CancellationToken cancellationToken)
    {
        var version = (await RunAsync(root, ["--version"], cancellationToken)).Trim();
        var list = await RunAsync(root, ["--list-sdks"], cancellationToken);
        foreach (var line in list.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = line.IndexOf(" [", StringComparison.Ordinal);
            if (separator < 0 || line[..separator] != version || !line.EndsWith(']'))
            {
                continue;
            }

            var sdk = System.IO.Path.Combine(line[(separator + 2)..^1], version);
            if (File.Exists(System.IO.Path.Combine(sdk, "MSBuild.dll")))
            {
                return new DotnetSdk(root, version, sdk);
            }
        }

        throw new InvalidDataException($"The product selected SDK '{version}', but its MSBuild installation was not found for '{root}'.");
    }

    public void Register()
    {
        lock (Registration)
        {
            if (_registeredPath is null)
            {
                MSBuildLocator.RegisterMSBuildPath(Path);
                _registeredPath = Path;
            }
            else if (!string.Equals(_registeredPath, Path, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"This process already registered SDK '{_registeredPath}' instead of '{Path}'.");
            }
        }
    }

    public async Task<ProjectFacts> EvaluateAsync(string project, string? framework, CancellationToken cancellationToken, string configuration = "Release")
    {
        var args = new List<string>
        {
            "msbuild", project, "-nologo", $"-p:Configuration={configuration}",
            "-getProperty:TargetFramework,TargetFrameworks,TargetPath,AssemblyName,PackageId,Version,ProjectAssetsFile,Configuration,RuntimeIdentifier,TargetFrameworkMoniker",
        };
        if (framework is not null)
        {
            args.Add($"-p:TargetFramework={framework}");
        }

        var raw = await RunAsync(Root, args, cancellationToken);
        using var json = JsonDocument.Parse(raw);
        var values = json.RootElement.GetProperty("Properties");
        string Value(string name) => values.GetProperty(name).GetString() ?? "";
        return new ProjectFacts(Value("TargetFramework"), Value("TargetFrameworks"), Value("TargetPath"), Value("AssemblyName"),
            Value("PackageId"), Value("Version"), Value("ProjectAssetsFile"), Value("Configuration"), Value("RuntimeIdentifier"), Value("TargetFrameworkMoniker"));
    }

    private static async Task<string> RunAsync(string root, IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en-US";
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException("Could not start dotnet.");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            throw;
        }

        var stdout = await output;
        var stderr = await errors;
        if (process.ExitCode != 0)
        {
            throw new InvalidDataException($"dotnet {string.Join(' ', args)} failed in '{root}' (exit {process.ExitCode}): {stdout}{stderr}");
        }

        return stdout;
    }
}

internal sealed record ProjectFacts(string Framework, string Frameworks, string TargetPath, string AssemblyName,
    string PackageId, string Version, string Assets, string Configuration = "Release", string RuntimeIdentifier = "", string TargetFrameworkMoniker = "");
