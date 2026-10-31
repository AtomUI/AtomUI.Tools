using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Reader;
using AtomUI.Tools.LLMsGenerator.Verification;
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
            var forbiddenPatterns = LLMsGeneratorConfigReader.CompileForbiddenPatterns(config, configPath);

            return command switch
            {
                "generate" => RunGenerate(sourceRoot, targetRoot, config, forbiddenPatterns),
                "verify" => RunVerify(sourceRoot, targetRoot, config, forbiddenPatterns),
                _ => Fail($"Unknown command '{command}'.")
            };
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"{exception.GetType().Name}: {exception.Message}");
            return 1;
        }
    }

    private static int RunGenerate(
        string sourceRoot,
        string targetRoot,
        LLMsGeneratorConfig config,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var (models, readDiagnostics) = ReadModels(sourceRoot, config, forbiddenPatterns);
        if (readDiagnostics.Count > 0)
        {
            PrintDiagnostics(readDiagnostics);
            return 1;
        }

        var projectId = ControlInventory.SanitizeProjectId(config.ProjectId);
        var files = LLMsDocumentationWriter.WriteAll(models, config);
        LLMsDocumentationWriter.WriteFiles(targetRoot, files, projectId);
        LLMsRepositoryIndexWriter.Write(targetRoot);

        var diagnostics = LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, projectId, forbiddenPatterns)
                             .Concat(LLMsVerifier.VerifyRepositoryIndex(targetRoot))
                             .ToArray();
        if (diagnostics.Length > 0)
        {
            PrintDiagnostics(diagnostics);
            return 1;
        }

        Console.WriteLine($"Generated {models.Count} controls and {files.Count} LLMS files for {config.ProjectId}.");
        return 0;
    }

    private static int RunVerify(
        string sourceRoot,
        string targetRoot,
        LLMsGeneratorConfig config,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var (models, readDiagnostics) = ReadModels(sourceRoot, config, forbiddenPatterns);
        if (readDiagnostics.Count > 0)
        {
            PrintDiagnostics(readDiagnostics);
            return 1;
        }

        var projectId = ControlInventory.SanitizeProjectId(config.ProjectId);
        var files = LLMsDocumentationWriter.WriteAll(models, config);
        var diagnostics = LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, projectId, forbiddenPatterns)
                             .Concat(LLMsVerifier.VerifyRepositoryIndex(targetRoot))
                             .ToArray();
        if (diagnostics.Length > 0)
        {
            PrintDiagnostics(diagnostics);
            return 1;
        }

        Console.WriteLine($"Verified {models.Count} controls and {files.Count} LLMS files for {config.ProjectId}.");
        return 0;
    }

    private static (IReadOnlyList<ControlDocModel> Models, IReadOnlyList<string> Diagnostics) ReadModels(
        string sourceRoot,
        LLMsGeneratorConfig config,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var controls = DiscoverControls(sourceRoot, config);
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
        LLMsGeneratorConfig config)
    {
        var projectRoot = ControlInventory.SanitizeProjectId(config.ProjectId);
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
        Console.WriteLine("  atomui-llms-gen <command> <sourceRoot> <targetRoot> [--config <relative-config-path>]");
        Console.WriteLine("Commands:");
        Console.WriteLine("  generate   Write generated LLMS files into the target repository and rebuild the repository index.");
        Console.WriteLine("  verify     Regenerate in memory and compare with the target repository without modifying it.");
    }
}
