using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class ProgramTests
{
    [Fact]
    public void MissingArgumentsFailWithUsage()
    {
        Program.Main([]).ShouldBe(1);
        Program.Main(["generate", FixtureRepository.RootPath]).ShouldBe(1);
    }

    [Fact]
    public void UnknownCommandFails()
    {
        Program.Main(["explode", FixtureRepository.RootPath, FixtureRepository.CreateTempTargetRoot()]).ShouldBe(1);
    }

    [Fact]
    public void MissingSourceRootFails()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Program.Main(["generate", "/does/not/exist", targetRoot]).ShouldBe(1);
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void GenerateWritesProjectFilesAndRepositoryIndex()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Program.Main(["generate", FixtureRepository.RootPath, targetRoot]).ShouldBe(0);

            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/controls/fake-control/index-cn.md")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/controls/fake-control/semantic-cn.md")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/llms.txt")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/llms-full-cn.txt")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "llms.txt")).ShouldBeTrue();

            Program.Main(["verify", FixtureRepository.RootPath, targetRoot]).ShouldBe(0);
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void GenerateSupportsTwoProjectsSharingOneTargetRepository()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Program.Main(["generate", FixtureRepository.RootPath, targetRoot]).ShouldBe(0);
            Program.Main(["generate", FixtureRepository.MobileRootPath, targetRoot]).ShouldBe(0);

            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/controls/fake-control/index-cn.md")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.FakeMobile/controls/fake-toggle/index-en.md")).ShouldBeTrue();

            var repositoryIndex = File.ReadAllText(Path.Combine(targetRoot, "llms.txt"));
            repositoryIndex.ShouldContain("./AtomUI.Tools.Fake/llms.txt");
            repositoryIndex.ShouldContain("./AtomUI.Tools.FakeMobile/llms.txt");

            Program.Main(["verify", FixtureRepository.RootPath, targetRoot]).ShouldBe(0);
            Program.Main(["verify", FixtureRepository.MobileRootPath, targetRoot]).ShouldBe(0);
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void VerifyDetectsTamperedGeneratedFile()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Program.Main(["generate", FixtureRepository.RootPath, targetRoot]).ShouldBe(0);

            var indexPath = Path.Combine(targetRoot, "AtomUI.Tools.Fake/controls/fake-control/index-cn.md");
            File.WriteAllText(indexPath, "hand edited");

            Program.Main(["verify", FixtureRepository.RootPath, targetRoot]).ShouldBe(1);
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void GenerateAndVerifyReportMissingSourceDocuments()
    {
        using var workingCopy = FixtureRepository.CreateWorkingCopy();
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            File.Delete(Path.Combine(workingCopy.Root, "docs/controls/general/fake-control/changelog.md"));

            Program.Main(["generate", workingCopy.Root, targetRoot]).ShouldBe(1);
            Program.Main(["verify", workingCopy.Root, targetRoot]).ShouldBe(1);
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void TopLevelErrorsIncludeExceptionTypeName()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        using var stderr = new StringWriter();
        var originalError = Console.Error;
        Console.SetError(stderr);
        try
        {
            Program.Main(["generate", "/does/not/exist", targetRoot]).ShouldBe(1);
            stderr.ToString().ShouldContain("DirectoryNotFoundException");
        }
        finally
        {
            Console.SetError(originalError);
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void CustomConfigPathIsResolvedAgainstSourceRoot()
    {
        using var workingCopy = FixtureRepository.CreateWorkingCopy();
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            var customConfig = Path.Combine(workingCopy.Root, "llms.custom.json");
            File.Copy(
                Path.Combine(workingCopy.Root, "docs/AI/generated/llms.config.json"),
                customConfig);

            Program.Main(["generate", workingCopy.Root, targetRoot, "--config", "llms.custom.json"]).ShouldBe(0);
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/llms.txt")).ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }
}
