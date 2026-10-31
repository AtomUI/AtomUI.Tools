using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Reader;
using AtomUI.Tools.LLMsGenerator.Writers;

namespace AtomUI.Tools.LLMsGenerator.Tests;

internal static class FixtureRepository
{
    public const string Version = "1.0.0";

    public static string RootPath => FindFixturePath("fake-repository");

    public static string MobileRootPath => FindFixturePath("fake-mobile-repository");

    public static LLMsGeneratorConfig ReadConfig(string repositoryRoot)
    {
        return LLMsGeneratorConfigReader.Read(
            Path.Combine(repositoryRoot, "docs/AI/generated/llms.config.json"));
    }

    public static IReadOnlyList<LLMsForbiddenPattern> CompileForbiddenPatterns(string repositoryRoot)
    {
        var configPath = Path.Combine(repositoryRoot, "docs/AI/generated/llms.config.json");
        return LLMsGeneratorConfigReader.CompileForbiddenPatterns(ReadConfig(repositoryRoot), configPath);
    }

    public static IReadOnlyList<ControlDocumentInfo> DiscoverControls(string repositoryRoot)
    {
        var config = ReadConfig(repositoryRoot);
        var projectRoot = ControlInventory.SanitizeProjectId(config.ProjectId);
        return config.ControlSets
                     .SelectMany(controlSet => ControlInventory.Discover(
                         repositoryRoot,
                         controlSet,
                         projectRoot,
                         Version,
                         config.DefaultLanguage))
                     .ToArray();
    }

    public static IReadOnlyList<ControlDocModel> ReadModels(string repositoryRoot)
    {
        var configPath = Path.Combine(repositoryRoot, "docs/AI/generated/llms.config.json");
        var config = LLMsGeneratorConfigReader.Read(configPath);
        var forbiddenPatterns = LLMsGeneratorConfigReader.CompileForbiddenPatterns(config, configPath);
        return ControlDocReader.ReadAll(repositoryRoot, DiscoverControls(repositoryRoot), config, forbiddenPatterns);
    }

    public static WorkingCopy CreateWorkingCopy(string repositoryName = "fake-repository")
    {
        var directory = Directory.CreateTempSubdirectory("atomui-tools-llms-fixture-");
        CopyTree(FindFixturePath(repositoryName), directory.FullName);
        return new WorkingCopy(directory.FullName);
    }

    public static string CreateTempTargetRoot()
    {
        var directory = Directory.CreateTempSubdirectory("atomui-tools-llms-target-");
        return directory.FullName;
    }

    private static string FindFixturePath(string repositoryName)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "AtomUI.Tools.slnx")))
            {
                return Path.Combine(current.FullName, "tests", "AtomUI.Tools.LLMsGenerator.Tests", "fixtures", repositoryName);
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Unable to locate AtomUI.Tools repository root.");
    }

    private static void CopyTree(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }

        foreach (var subDirectory in Directory.GetDirectories(source))
        {
            CopyTree(subDirectory, Path.Combine(destination, Path.GetFileName(subDirectory)));
        }
    }

    internal sealed class TargetRoot : IDisposable
    {
        public TargetRoot(string root)
        {
            Root = root;
        }

        public string Root { get; }

        public void Dispose()
        {
            TryDelete(Root);
        }
    }

    internal sealed class WorkingCopy : IDisposable
    {
        public WorkingCopy(string root)
        {
            Root = root;
        }

        public string Root { get; }

        public void Dispose()
        {
            TryDelete(Root);
        }
    }

    private static void TryDelete(string root)
    {
        try
        {
            Directory.Delete(root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
