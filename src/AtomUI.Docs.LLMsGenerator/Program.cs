using AtomUI.Docs.LLMsGenerator.Catalog;
using AtomUI.Docs.LLMsGenerator.Config;
using AtomUI.Docs.LLMsGenerator.Reader;
using AtomUI.Docs.LLMsGenerator.Verification;
using AtomUI.Docs.LLMsGenerator.Writers;

namespace AtomUI.Docs.LLMsGenerator;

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
            var command = args[0];
            if (args.Length < 3)
            {
                throw new ArgumentException("Both <sourceRoot> and <targetRoot> are required.");
            }

            var sourceRoot = Path.GetFullPath(args[1]);
            if (!Directory.Exists(sourceRoot))
            {
                throw new DirectoryNotFoundException($"Source root was not found: {sourceRoot}");
            }

            var targetRoot = Path.GetFullPath(args[2]);
            var configPath = ReadConfigPath(args);
            var config = LLMsGeneratorConfigReader.Read(Path.GetFullPath(Path.Combine(sourceRoot, configPath)));

            return command switch
            {
                "generate" => RunGenerate(sourceRoot, targetRoot, config),
                "verify" => RunVerify(sourceRoot, targetRoot, config),
                _ => Fail($"Unknown command '{command}'.")
            };
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static int RunGenerate(string sourceRoot, string targetRoot, LLMsGeneratorConfig config)
    {
        var models = ReadModels(sourceRoot, config);
        var sourceDiagnostics = models.SelectMany(LLMsVerifier.ValidateSource).ToArray();
        if (sourceDiagnostics.Length > 0)
        {
            foreach (var diagnostic in sourceDiagnostics)
            {
                Console.Error.WriteLine(diagnostic);
            }

            return 1;
        }

        var projectId = LLMsDocumentationWriter.SanitizeProjectId(config.ProjectId);
        var files = LLMsDocumentationWriter.WriteAll(models, config);
        LLMsDocumentationWriter.WriteFiles(targetRoot, files, projectId);
        LLMsRepositoryIndexWriter.Write(targetRoot);

        var diagnostics = LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, projectId)
                             .Concat(LLMsVerifier.VerifyRepositoryIndex(targetRoot))
                             .ToArray();
        if (diagnostics.Length > 0)
        {
            foreach (var diagnostic in diagnostics)
            {
                Console.Error.WriteLine(diagnostic);
            }

            return 1;
        }

        Console.WriteLine($"Generated {models.Count} controls and {files.Count} LLMS files for {config.ProjectId}.");
        return 0;
    }

    private static int RunVerify(string sourceRoot, string targetRoot, LLMsGeneratorConfig config)
    {
        var projectId = LLMsDocumentationWriter.SanitizeProjectId(config.ProjectId);
        var controls = DiscoverControls(sourceRoot, config);
        var missingFiles = controls.SelectMany(EnumerateRequiredSourceFiles)
                                   .Where(path => !File.Exists(path))
                                   .Select(path => $"Missing source document: {path}");
        var models = ControlDocReader.ReadAll(sourceRoot, controls, config);
        var files = LLMsDocumentationWriter.WriteAll(models, config);
        var diagnostics = missingFiles
            .Concat(models.SelectMany(LLMsVerifier.ValidateSource))
            .Concat(LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, projectId))
            .Concat(LLMsVerifier.VerifyRepositoryIndex(targetRoot))
            .ToArray();

        if (diagnostics.Length > 0)
        {
            foreach (var diagnostic in diagnostics)
            {
                Console.Error.WriteLine(diagnostic);
            }

            return 1;
        }

        Console.WriteLine($"Verified {models.Count} controls and {files.Count} LLMS files for {config.ProjectId}.");
        return 0;
    }

    private static IReadOnlyList<ControlDocModel> ReadModels(string sourceRoot, LLMsGeneratorConfig config)
    {
        var controls = DiscoverControls(sourceRoot, config);
        return ControlDocReader.ReadAll(sourceRoot, controls, config);
    }

    private static IReadOnlyList<ControlDocumentInfo> DiscoverControls(
        string sourceRoot,
        LLMsGeneratorConfig config)
    {
        var projectRoot = LLMsDocumentationWriter.SanitizeProjectId(config.ProjectId);
        return config.ControlSets
            .SelectMany(controlSet => ControlInventory.Discover(
                sourceRoot,
                controlSet,
                projectRoot,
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

    private static string ReadConfigPath(IReadOnlyList<string> args)
    {
        for (var index = 3; index < args.Count; index++)
        {
            if (args[index] == "--config")
            {
                if (index + 1 >= args.Count)
                {
                    throw new ArgumentException("Missing value for --config.");
                }

                return args[index + 1];
            }
        }

        return DefaultConfigPath;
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
        Console.WriteLine("  dotnet run --project src/AtomUI.Docs.LLMsGenerator/AtomUI.Docs.LLMsGenerator.csproj -- <command> <sourceRoot> <targetRoot> [--config <relative-config-path>]");
        Console.WriteLine("Commands:");
        Console.WriteLine("  generate   Write generated LLMS files into the target repository and rebuild the repository index.");
        Console.WriteLine("  verify     Regenerate in memory and compare with the target repository without modifying it.");
    }
}
