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
        Program.Main(["explode", FixtureRepository.RootPath, FixtureRepository.CreateTempTargetRoot(), "--product-version", FixtureRepository.Version]).ShouldBe(1);
    }

    [Fact]
    public void MissingSourceRootFails()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Program.Main(["generate", "/does/not/exist", targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(1);
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void GenerateWritesProjectFilesAndLibraryIndexes()
    {
        var targetRoot = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Program.Main(["generate", FixtureRepository.RootPath, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(0);

            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/semantic-cn.md")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/llms.txt")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/llms-full-cn.txt")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/llms.txt")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/manifest.json")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "llms.txt")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "manifest.json")).ShouldBeTrue();

            Program.Main(["verify", FixtureRepository.RootPath, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(0);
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
            Program.Main(["generate", FixtureRepository.RootPath, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(0);
            Program.Main(["generate", FixtureRepository.MobileRootPath, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(0);

            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md")).ShouldBeTrue();
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.FakeMobile/1.0.0/controls/fake-toggle/index-en.md")).ShouldBeTrue();

            var repositoryIndex = File.ReadAllText(Path.Combine(targetRoot, "llms.txt"));
            repositoryIndex.ShouldContain("](./AtomUI.Tools.Fake/llms.txt)");
            repositoryIndex.ShouldContain("](./AtomUI.Tools.FakeMobile/llms.txt)");

            Program.Main(["verify", FixtureRepository.RootPath, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(0);
            Program.Main(["verify", FixtureRepository.MobileRootPath, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(0);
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
            Program.Main(["generate", FixtureRepository.RootPath, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(0);

            var indexPath = Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md");
            File.WriteAllText(indexPath, "hand edited");

            Program.Main(["verify", FixtureRepository.RootPath, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(1);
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

            Program.Main(["generate", workingCopy.Root, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(1);
            Program.Main(["verify", workingCopy.Root, targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(1);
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
            Program.Main(["generate", "/does/not/exist", targetRoot, "--product-version", FixtureRepository.Version]).ShouldBe(1);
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

            Program.Main(["generate", workingCopy.Root, targetRoot, "--config", "llms.custom.json", "--product-version", FixtureRepository.Version]).ShouldBe(0);
            File.Exists(Path.Combine(targetRoot, "AtomUI.Tools.Fake/1.0.0/llms.txt")).ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(targetRoot, recursive: true);
        }
    }

    [Fact]
    public void GenerateRequiresProductVersion()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        using var stderr = new StringWriter();
        var originalError = Console.Error;
        Console.SetError(stderr);
        try
        {
            Program.Main(["generate", FixtureRepository.RootPath, root]).ShouldBe(1);
            stderr.ToString().ShouldContain("--product-version is required.");
            Program.Main(["generate", FixtureRepository.RootPath, root, "--product-version", "v1.0.0"]).ShouldBe(1);
            stderr.ToString().ShouldContain("'v1.0.0' is not a valid product version.");
            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0", "--force"]).ShouldBe(1);
            stderr.ToString().ShouldContain("--force is only valid for generate.");
            Directory.EnumerateFileSystemEntries(root).ShouldBeEmpty();
        }
        finally
        {
            Console.SetError(originalError);
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ParseOptionsReadsPositionalArgumentsAndOptions()
    {
        var options = Program.ParseOptions(
        [
            "generate", "src", "lib", "--force", "--source-commit", "abc123", "--config", "x.json",
            "--product-version", "6.2.0-beta.1"
        ]);

        options.Command.ShouldBe("generate");
        options.SourceRoot.ShouldBe(Path.GetFullPath("src"));
        options.LibraryRoot.ShouldBe(Path.GetFullPath("lib"));
        options.ConfigPath.ShouldBe("x.json");
        options.Version.ToString().ShouldBe("6.2.0-beta.1");
        options.SourceCommit.ShouldBe("abc123");
        options.Force.ShouldBeTrue();

        var defaults = Program.ParseOptions(["verify", "src", "lib", "--product-version", "1.0.0"]);
        defaults.ConfigPath.ShouldBe("docs/AI/generated/llms.config.json");
        defaults.SourceCommit.ShouldBeNull();
        defaults.Force.ShouldBeFalse();

        Should.Throw<ArgumentException>(() => Program.ParseOptions(["generate", "src", "lib", "--product-version"]));
        Should.Throw<ArgumentException>(() => Program.ParseOptions(["generate", "src", "lib", "--product-version", "1.0.0", "--bogus"]));
    }

    [Fact]
    public void GenerateRefusesPublishedVersionWithoutForce()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        using var stderr = new StringWriter();
        var originalError = Console.Error;
        Console.SetError(stderr);
        try
        {
            Generate(root, "1.0.0").ShouldBe(0);
            var index = Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md");
            File.AppendAllText(index, "hand edit\n");

            Generate(root, "1.0.0").ShouldBe(1);
            stderr.ToString().ShouldContain("already published");
            File.ReadAllText(index).ShouldEndWith("hand edit\n");

            Generate(root, "1.0.0", "--force").ShouldBe(0);
            File.ReadAllText(index).ShouldNotContain("hand edit");
        }
        finally
        {
            Console.SetError(originalError);
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void PartialVersionDirectoryStillCountsAsPublished()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/controls"));

            Generate(root, "1.0.0").ShouldBe(1);
            File.Exists(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/llms.txt")).ShouldBeFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ProductEntryLinksLatestVersionAndIgnoresNonVersionDirectories()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, "1.0.0").ShouldBe(0);
            Generate(root, "1.1.0-beta.1").ShouldBe(0);
            Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/notes"));
            File.WriteAllText(Path.Combine(root, "AtomUI.Tools.Fake/notes/manifest.json"), "{}");
            Generate(root, "1.0.2").ShouldBe(0);

            var entry = File.ReadAllText(Path.Combine(root, "AtomUI.Tools.Fake/llms.txt"));
            entry.ShouldContain("当前版本：`1.0.2`");
            entry.ShouldContain("](./1.0.2/llms-full-cn.txt)");
            entry.ShouldNotContain("notes");
            File.ReadAllText(Path.Combine(root, "llms.txt")).ShouldNotContain("1.1.0-beta.1");
            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0"]).ShouldBe(0);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void GenerationIsDeterministic()
    {
        var a = FixtureRepository.CreateTempTargetRoot();
        var b = FixtureRepository.CreateTempTargetRoot();
        try
        {
            foreach (var root in new[] { a, b })
            {
                Program.Main(["generate", FixtureRepository.RootPath, root, "--product-version", "1.0.0", "--source-commit", "abc"]).ShouldBe(0);
                Program.Main(["generate", FixtureRepository.MobileRootPath, root, "--product-version", "2.0.0", "--source-commit", "abc"]).ShouldBe(0);
            }

            SnapshotBytes(a).Keys.ShouldBe(SnapshotBytes(b).Keys);
            var left = SnapshotBytes(a);
            var right = SnapshotBytes(b);
            left.Count.ShouldBeGreaterThan(0);
            foreach (var (path, bytes) in left)
            {
                bytes.ShouldBe(right[path], path);
            }
        }
        finally
        {
            Directory.Delete(a, recursive: true);
            Directory.Delete(b, recursive: true);
        }
    }

    [Fact]
    public void VerifyPassesAfterOtherProductsPublish()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, "1.0.0").ShouldBe(0);
            Program.Main(["generate", FixtureRepository.MobileRootPath, root, "--product-version", "2.0.0"]).ShouldBe(0);

            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0"]).ShouldBe(0);
            Program.Main(["verify", FixtureRepository.MobileRootPath, root, "--product-version", "2.0.0"]).ShouldBe(0);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void GenerateRejectsInvalidContentBeforeWriting()
    {
        using var workingCopy = FixtureRepository.CreateWorkingCopy();
        var root = FixtureRepository.CreateTempTargetRoot();
        using var stderr = new StringWriter();
        var originalError = Console.Error;
        Console.SetError(stderr);
        try
        {
            Program.Main(["generate", workingCopy.Root, root, "--product-version", "1.0.0"]).ShouldBe(0);
            var before = SnapshotBytes(root);

            var overview = Path.Combine(workingCopy.Root, "docs/controls/general/fake-control/overview.md");
            File.WriteAllText(
                overview,
                File.ReadAllText(overview).Replace(
                    "| 摘要 | 触发动作并展示状态的合成控件。 |",
                    "| 摘要 | TODO 触发动作并展示状态的合成控件。 |",
                    StringComparison.Ordinal));

            Program.Main(["generate", workingCopy.Root, root, "--product-version", "1.1.0"]).ShouldBe(1);
            stderr.ToString().ShouldContain("placeholder marker found");
            Directory.Exists(Path.Combine(root, "AtomUI.Tools.Fake/1.1.0")).ShouldBeFalse();
            var after = SnapshotBytes(root);
            after.Keys.ShouldBe(before.Keys);
            foreach (var (path, bytes) in before)
            {
                after[path].ShouldBe(bytes, path);
            }

            Program.Main(["generate", workingCopy.Root, root, "--product-version", "1.0.0", "--force"]).ShouldBe(1);
            var forced = SnapshotBytes(root);
            foreach (var (path, bytes) in before)
            {
                forced[path].ShouldBe(bytes, path);
            }
        }
        finally
        {
            Console.SetError(originalError);
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void VerifyReusesRecordedSourceCommit()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, "1.0.0", "--source-commit", "abc").ShouldBe(0);
            File.ReadAllText(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/manifest.json")).ShouldContain("\"sourceCommit\": \"abc\"");

            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0"]).ShouldBe(0);
            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0", "--source-commit", "abc"]).ShouldBe(0);
            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0", "--source-commit", "def"]).ShouldBe(1);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static SortedDictionary<string, byte[]> SnapshotBytes(string root)
    {
        var result = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            result[Path.GetRelativePath(root, file).Replace('\\', '/')] = File.ReadAllBytes(file);
        }

        return result;
    }

    private static int Generate(string root, string version, params string[] extra)
    {
        return Program.Main(["generate", FixtureRepository.RootPath, root, "--product-version", version, .. extra]);
    }
}
