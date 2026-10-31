using System.Text.Json;
using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Reader;
using AtomUI.Tools.LLMsGenerator.Verification;
using AtomUI.Tools.LLMsGenerator.Versioning;
using AtomUI.Tools.LLMsGenerator.Writers;

namespace AtomUI.Tools.LLMsGenerator;

internal static class Program
{
    private const string DefaultConfigPath = "docs/AI/generated/llms.config.json";

    public static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            PrintUsage();
            return args.Length == 0 ? 1 : 0;
        }

        try
        {
            var options = ParseOptions(args);
            if (!Directory.Exists(options.SourceRoot))
            {
                throw new DirectoryNotFoundException($"Source root was not found: {options.SourceRoot}");
            }

            var config = LLMsGeneratorConfigReader.Read(Path.GetFullPath(Path.Combine(options.SourceRoot, options.ConfigPath)));
            var forbiddenPatterns = LLMsGeneratorConfigReader.CompileForbiddenPatterns(config, options.ConfigPath);
            // verify reuses the commit recorded by generate so that a documented verify without --source-commit
            // matches; an explicit --source-commit always wins.
            var sourceCommit = options.SourceCommit ?? (options.Command == "verify"
                ? ReadRecordedSourceCommit(options.LibraryRoot, config, options.Version)
                : GitHeadReader.TryRead(options.SourceRoot));
            var build = new LLMsBuildInfo(
                options.Version,
                sourceCommit,
                typeof(Program).Assembly.GetName().Version!.ToString(3));

            return options.Command switch
            {
                "generate" => RunGenerate(options, config, build, forbiddenPatterns),
                "verify" => RunVerify(options, config, build, forbiddenPatterns),
                _ => Fail($"Unknown command '{options.Command}'.")
            };
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"{exception.GetType().Name}: {exception.Message}");
            return 1;
        }
    }

    internal static LLMsCommandOptions ParseOptions(IReadOnlyList<string> args)
    {
        if (args.Count < 3)
        {
            throw new ArgumentException("<command>, <sourceRoot> and <libraryRoot> are required.");
        }

        var command = args[0];
        string? productVersion = null;
        string? sourceCommit = null;
        var configPath = DefaultConfigPath;
        var force = false;
        for (var index = 3; index < args.Count; index++)
        {
            switch (args[index])
            {
                case "--product-version":
                    productVersion = ReadOptionValue(args, ref index);
                    break;
                case "--source-commit":
                    sourceCommit = ReadOptionValue(args, ref index);
                    break;
                case "--config":
                    configPath = ReadOptionValue(args, ref index);
                    break;
                case "--force":
                    force = true;
                    break;
                default:
                    throw new ArgumentException($"Unknown option '{args[index]}'.");
            }
        }

        if (productVersion is null)
        {
            throw new ArgumentException("--product-version is required.");
        }

        if (force && command != "generate")
        {
            throw new ArgumentException("--force is only valid for generate.");
        }

        return new LLMsCommandOptions(
            command,
            Path.GetFullPath(args[1]),
            Path.GetFullPath(args[2]),
            configPath,
            ProductVersion.Parse(productVersion),
            sourceCommit,
            force);
    }

    private static string ReadOptionValue(IReadOnlyList<string> args, ref int index)
    {
        if (index + 1 >= args.Count)
        {
            throw new ArgumentException($"Missing value for {args[index]}.");
        }

        index++;
        return args[index];
    }

    private static int RunGenerate(
        LLMsCommandOptions options,
        LLMsGeneratorConfig config,
        LLMsBuildInfo build,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var (models, readDiagnostics) = ReadModels(options.SourceRoot, config, build, forbiddenPatterns);
        if (readDiagnostics.Count > 0)
        {
            PrintDiagnostics(readDiagnostics);
            return 1;
        }

        var product = ControlInventory.SanitizeProjectId(config.ProjectId);
        var versionRoot = LLMsPaths.VersionRoot(product, build.Version.ToString());
        var files = LLMsDocumentationWriter.WriteAll(models, config, build);

        // Content rules and version-index links are checked in memory first, so an invalid version is never published.
        var preWriteDiagnostics = files.SelectMany(file => LLMsVerifier.ValidateGeneratedContent(file.Path, file.Content, forbiddenPatterns))
                                       .Concat(LLMsVerifier.VerifyFileLinks(options.LibraryRoot, files))
                                       .ToArray();
        if (preWriteDiagnostics.Length > 0)
        {
            PrintDiagnostics(preWriteDiagnostics);
            return 1;
        }

        LLMsDocumentationWriter.WriteVersion(options.LibraryRoot, versionRoot, files, options.Force);
        var productFiles = LLMsLibraryIndexWriter.BuildProductFiles(options.LibraryRoot, product);
        LLMsLibraryIndexWriter.Write(options.LibraryRoot, productFiles);
        var rootFiles = LLMsLibraryIndexWriter.BuildRootFiles(options.LibraryRoot);
        LLMsLibraryIndexWriter.Write(options.LibraryRoot, rootFiles);

        var diagnostics = LLMsVerifier.VerifyGeneratedFiles(options.LibraryRoot, files, versionRoot, forbiddenPatterns)
                             .Concat(LLMsVerifier.VerifyLibraryIndexes(options.LibraryRoot, product))
                             .Concat(LLMsVerifier.VerifyLinks(options.LibraryRoot, product))
                             .Concat(LLMsVerifier.VerifyManifestIntegrity(options.LibraryRoot, product))
                             .ToArray();
        if (diagnostics.Length > 0)
        {
            PrintDiagnostics(diagnostics);
            return 1;
        }

        var fileCount = files.Count + productFiles.Count + rootFiles.Count;
        Console.WriteLine($"Generated {models.Count} controls and {fileCount} LLMS files for {product} {build.Version}.");
        return 0;
    }

    private static int RunVerify(
        LLMsCommandOptions options,
        LLMsGeneratorConfig config,
        LLMsBuildInfo build,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var (models, readDiagnostics) = ReadModels(options.SourceRoot, config, build, forbiddenPatterns);
        if (readDiagnostics.Count > 0)
        {
            PrintDiagnostics(readDiagnostics);
            return 1;
        }

        var product = ControlInventory.SanitizeProjectId(config.ProjectId);
        var versionRoot = LLMsPaths.VersionRoot(product, build.Version.ToString());
        var files = LLMsDocumentationWriter.WriteAll(models, config, build);
        var diagnostics = LLMsVerifier.VerifyGeneratedFiles(options.LibraryRoot, files, versionRoot, forbiddenPatterns)
                             .Concat(LLMsVerifier.VerifyLibraryIndexes(options.LibraryRoot, product))
                             .Concat(LLMsVerifier.VerifyLinks(options.LibraryRoot, product))
                             .Concat(LLMsVerifier.VerifyManifestIntegrity(options.LibraryRoot, product))
                             .ToArray();
        if (diagnostics.Length > 0)
        {
            PrintDiagnostics(diagnostics);
            return 1;
        }

        var fileCount = files.Count +
                        LLMsLibraryIndexWriter.BuildProductFiles(options.LibraryRoot, product).Count +
                        LLMsLibraryIndexWriter.BuildRootFiles(options.LibraryRoot).Count;
        Console.WriteLine($"Verified {models.Count} controls and {fileCount} LLMS files for {product} {build.Version}.");
        return 0;
    }

    /// <summary>The <c>sourceCommit</c> of the on-disk version manifest; null when the manifest or the field is absent.</summary>
    private static string? ReadRecordedSourceCommit(string libraryRoot, LLMsGeneratorConfig config, ProductVersion version)
    {
        var product = ControlInventory.SanitizeProjectId(config.ProjectId);
        var path = Path.Combine(libraryRoot, LLMsPaths.VersionManifest(product, version.ToString()));
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(path));
            return manifest.RootElement.ValueKind == JsonValueKind.Object &&
                   manifest.RootElement.TryGetProperty("sourceCommit", out var sourceCommit) &&
                   sourceCommit.ValueKind == JsonValueKind.String
                ? sourceCommit.GetString()
                : null;
        }
        catch (JsonException)
        {
            // A malformed manifest is reported as stale by the generated-file comparison.
            return null;
        }
    }

    private static (IReadOnlyList<ControlDocModel> Models, IReadOnlyList<string> Diagnostics) ReadModels(
        string sourceRoot,
        LLMsGeneratorConfig config,
        LLMsBuildInfo build,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var controls = DiscoverControls(sourceRoot, config, build);
        var missingDiagnostics = controls.SelectMany(EnumerateRequiredSourceFiles)
                                         .Where(path => !File.Exists(path))
                                         .Select(path => $"Missing source document: {path}")
                                         .ToArray();
        if (missingDiagnostics.Length > 0)
        {
            return ([], missingDiagnostics);
        }

        var models = ControlDocReader.ReadAll(sourceRoot, controls, config, forbiddenPatterns);
        return (models, models.SelectMany(LLMsVerifier.ValidateSource).ToArray());
    }

    private static IReadOnlyList<ControlDocumentInfo> DiscoverControls(
        string sourceRoot,
        LLMsGeneratorConfig config,
        LLMsBuildInfo build)
    {
        var product = ControlInventory.SanitizeProjectId(config.ProjectId);
        return config.ControlSets
            .SelectMany(controlSet => ControlInventory.Discover(
                sourceRoot,
                controlSet,
                product,
                build.Version.ToString(),
                config.DefaultLanguage))
            .ToArray();
    }

    private static IEnumerable<string> EnumerateRequiredSourceFiles(ControlDocumentInfo control)
    {
        yield return control.OverviewPath;
        yield return control.ImplementationPath;
        if (control.SemanticPartPath is not null)
        {
            yield return control.SemanticPartPath;
        }
        yield return control.ChangelogPath;
    }

    private static void PrintDiagnostics(IEnumerable<string> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            Console.Error.WriteLine(diagnostic);
        }
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        PrintUsage();
        return 1;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage:");
        Console.WriteLine("  atomui-llms-gen generate <sourceRoot> <libraryRoot> --product-version <semver> [--source-commit <sha>] [--force] [--config <path>]");
        Console.WriteLine("  atomui-llms-gen verify   <sourceRoot> <libraryRoot> --product-version <semver> [--source-commit <sha>] [--config <path>]");
        Console.WriteLine("Commands:");
        Console.WriteLine("  generate   Write one product version into the LLMS library and rebuild the product entry and library index.");
        Console.WriteLine("  verify     Regenerate in memory and compare with the LLMS library without modifying it.");
        Console.WriteLine("Options:");
        Console.WriteLine("  --product-version  Required. SemVer 2.0 product version without 'v' prefix or build metadata.");
        Console.WriteLine("  --source-commit    Source commit recorded for the version (verify defaults to the recorded one).");
        Console.WriteLine("  --force            generate only: rewrite an already published version directory.");
        Console.WriteLine("  --config           Config path relative to <sourceRoot> (default docs/AI/generated/llms.config.json).");
    }

    internal sealed record LLMsCommandOptions(
        string Command,
        string SourceRoot,
        string LibraryRoot,
        string ConfigPath,
        ProductVersion Version,
        string? SourceCommit,
        bool Force);
}
