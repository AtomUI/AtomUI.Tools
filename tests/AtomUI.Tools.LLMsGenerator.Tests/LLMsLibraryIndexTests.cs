using System.Text.Json;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Verification;
using AtomUI.Tools.LLMsGenerator.Writers;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class LLMsLibraryIndexTests
{
    private const string Product = "AtomUI.Tools.Fake";

    [Fact]
    public void ProductEntryPointsAtLatestWithHistory()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            GenerateFourVersions(root);

            var entry = Read(root, "AtomUI.Tools.Fake/llms.txt");
            entry.ShouldStartWith("# AtomUI Tools Fake Controls\n\n> AtomUI Tools 合成测试产品。\n");
            entry.ShouldContain("当前版本：`1.0.1`");
            entry.ShouldContain("- [FakeControl](./1.0.1/controls/fake-control/index-cn.md): 触发动作并展示状态的合成控件。");
            entry.ShouldContain("- [全量文档](./1.0.1/llms-full-cn.txt)");
            var optional = entry[entry.IndexOf("\n## Optional\n", StringComparison.Ordinal)..];
            optional.ShouldEndWith(
                "- [AtomUI Tools Fake Controls 1.1.0-beta.1](./1.1.0-beta.1/llms.txt)\n- [AtomUI Tools Fake Controls 0.9.0](./0.9.0/llms.txt)\n");
            optional.ShouldNotContain("](./1.0.0/llms.txt)");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ProductEntryIsDerivedFromLatestVersionIndex()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, FixtureRepository.RootPath, "1.0.0").ShouldBe(0);

            var index = Read(root, "AtomUI.Tools.Fake/1.0.0/llms.txt");
            var marker = "生成产物：由源文档生成，不要手工编辑。修改内容请回到控件文档、源码 public surface、Token 类型或生成数据、Gallery ShowCase 或源码结构。";
            var expected = index.Replace("# AtomUI Tools Fake Controls 1.0.0\n", "# AtomUI Tools Fake Controls\n", StringComparison.Ordinal)
                                .Replace(marker + "\n", marker + "\n\n当前版本：`1.0.0`\n", StringComparison.Ordinal)
                                .Replace("](./", "](./1.0.0/", StringComparison.Ordinal);
            Read(root, "AtomUI.Tools.Fake/llms.txt").ShouldBe(expected);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ProductManifestListsVersionsDescending()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            GenerateFourVersions(root);

            var text = Read(root, "AtomUI.Tools.Fake/manifest.json");
            text.ShouldEndWith("}\n");
            text.ShouldNotContain("\r");
            text.ShouldStartWith("{\n  \"schemaVersion\": 1,\n  \"product\": \"AtomUI.Tools.Fake\",\n  \"latest\": \"1.0.1\",\n  \"versions\": [\n");
            using var document = JsonDocument.Parse(text);
            var manifest = document.RootElement;
            manifest.GetProperty("schemaVersion").GetInt32().ShouldBe(1);
            manifest.GetProperty("product").GetString().ShouldBe(Product);
            manifest.GetProperty("latest").GetString().ShouldBe("1.0.1");
            var versions = manifest.GetProperty("versions").EnumerateArray().ToArray();
            versions.Select(version => version.GetProperty("version").GetString())
                    .ShouldBe(["1.1.0-beta.1", "1.0.1", "1.0.0", "0.9.0"]);
            versions.Select(version => version.GetProperty("prerelease").GetBoolean())
                    .ShouldBe([true, false, false, false]);
            versions[0].GetProperty("manifest").GetString().ShouldBe("1.1.0-beta.1/manifest.json");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void RootIndexListsEveryProductIncrementally()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, FixtureRepository.RootPath, "1.0.0").ShouldBe(0);
            Generate(root, FixtureRepository.MobileRootPath, "2.0.0").ShouldBe(0);
            Generate(root, FixtureRepository.RootPath, "1.0.1").ShouldBe(0);

            var index = Read(root, "llms.txt");
            index.ShouldBe(
                "# AtomUI LLMS\n\n" +
                "> AtomUI 生态各产品面向 LLM 的文档索引。\n\n" +
                "生成产物：由源文档生成，不要手工编辑。修改内容请回到控件文档、源码 public surface、Token 类型或生成数据、Gallery ShowCase 或源码结构。\n\n" +
                "## Products\n\n" +
                "- [AtomUI Tools Fake Controls](./AtomUI.Tools.Fake/llms.txt): AtomUI Tools 合成测试产品。\n" +
                "- [AtomUI Tools Fake Mobile](./AtomUI.Tools.FakeMobile/llms.txt): AtomUI Tools synthetic mobile product.\n");

            using var document = JsonDocument.Parse(Read(root, "manifest.json"));
            var manifest = document.RootElement;
            manifest.GetProperty("schemaVersion").GetInt32().ShouldBe(1);
            var products = manifest.GetProperty("products").EnumerateArray().ToArray();
            products.Length.ShouldBe(2);
            products[0].GetProperty("id").GetString().ShouldBe(Product);
            products[0].GetProperty("displayName").GetString().ShouldBe("AtomUI Tools Fake Controls");
            products[0].GetProperty("description").GetProperty("cn").GetString().ShouldBe("AtomUI Tools 合成测试产品。");
            products[0].GetProperty("defaultLanguage").GetString().ShouldBe("cn");
            products[0].GetProperty("latest").GetString().ShouldBe("1.0.1");
            products[0].GetProperty("manifest").GetString().ShouldBe("AtomUI.Tools.Fake/manifest.json");
            products[1].GetProperty("id").GetString().ShouldBe("AtomUI.Tools.FakeMobile");
            products[1].GetProperty("latest").GetString().ShouldBe("2.0.0");
            products[1].GetProperty("defaultLanguage").GetString().ShouldBe("en");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LibraryRebuildIgnoresNonProductEntries()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            File.WriteAllText(Path.Combine(root, "README.md"), "keep\n");
            Directory.CreateDirectory(Path.Combine(root, ".github/workflows"));
            Directory.CreateDirectory(Path.Combine(root, "Scratch"));

            Generate(root, FixtureRepository.RootPath, "1.0.0").ShouldBe(0);

            File.ReadAllText(Path.Combine(root, "README.md")).ShouldBe("keep\n");
            Directory.Exists(Path.Combine(root, ".github/workflows")).ShouldBeTrue();
            Read(root, "llms.txt").ShouldNotContain("Scratch");
            Read(root, "llms.txt").ShouldNotContain(".github");
            Read(root, "manifest.json").ShouldNotContain("Scratch");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ProductRebuildIgnoresNonVersionDirectories()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, FixtureRepository.RootPath, "1.0.0").ShouldBe(0);
            Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/draft"));
            Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/6.1"));
            Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/7.0.0"));

            Generate(root, FixtureRepository.RootPath, "1.0.1").ShouldBe(0);

            var manifest = Read(root, "AtomUI.Tools.Fake/manifest.json");
            manifest.ShouldNotContain("draft");
            manifest.ShouldNotContain("6.1");
            manifest.ShouldNotContain("7.0.0");
            Read(root, "AtomUI.Tools.Fake/llms.txt").ShouldContain("当前版本：`1.0.1`");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void VerifyDetectsStaleProductEntry()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, FixtureRepository.RootPath, "1.0.0").ShouldBe(0);
            LLMsVerifier.VerifyLibraryIndexes(root, Product).ShouldBeEmpty();

            File.AppendAllText(Path.Combine(root, "AtomUI.Tools.Fake/llms.txt"), "x\n");

            LLMsVerifier.VerifyLibraryIndexes(root, Product)
                        .ShouldContain(diagnostic => diagnostic.Contains("AtomUI.Tools.Fake/llms.txt", StringComparison.Ordinal) &&
                                                     diagnostic.Contains("is stale", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void VerifyDetectsMissingLibraryIndexes()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, FixtureRepository.RootPath, "1.0.0").ShouldBe(0);
            File.Delete(Path.Combine(root, "manifest.json"));
            File.Delete(Path.Combine(root, "AtomUI.Tools.Fake/llms.txt"));

            var diagnostics = LLMsVerifier.VerifyLibraryIndexes(root, Product);

            diagnostics.ShouldContain("manifest.json is missing.");
            diagnostics.ShouldContain("AtomUI.Tools.Fake/llms.txt is missing.");
            Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0"]).ShouldBe(1);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void BuildFilesAreDeterministicAndMatchDisk()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, FixtureRepository.RootPath, "1.0.0").ShouldBe(0);

            var files = LLMsLibraryIndexWriter.BuildProductFiles(root, Product)
                                              .Concat(LLMsLibraryIndexWriter.BuildRootFiles(root))
                                              .ToArray();

            files.Select(file => file.Path)
                 .ShouldBe(["AtomUI.Tools.Fake/llms.txt", "AtomUI.Tools.Fake/manifest.json", "llms.txt", "manifest.json"]);
            foreach (var file in files)
            {
                Read(root, file.Path).ShouldBe(file.Content, file.Path);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ProductEntryRequiresGeneratedMarkerInVersionIndex()
    {
        var root = FixtureRepository.CreateTempTargetRoot();
        try
        {
            Generate(root, FixtureRepository.RootPath, "1.0.0").ShouldBe(0);
            var indexPath = Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/llms.txt");
            var marker = LLMsLanguages.Get("cn").GeneratedMarker;
            File.WriteAllText(indexPath, File.ReadAllText(indexPath).Replace(marker + "\n", string.Empty, StringComparison.Ordinal));

            var exception = Should.Throw<InvalidOperationException>(() => LLMsLibraryIndexWriter.BuildProductFiles(root, Product));
            exception.Message.ShouldContain("AtomUI.Tools.Fake/1.0.0/llms.txt");
            exception.Message.ShouldContain("generated marker");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void GenerateFourVersions(string root)
    {
        Generate(root, FixtureRepository.RootPath, "1.0.0").ShouldBe(0);
        Generate(root, FixtureRepository.RootPath, "1.0.1").ShouldBe(0);
        Generate(root, FixtureRepository.RootPath, "1.1.0-beta.1").ShouldBe(0);
        Generate(root, FixtureRepository.RootPath, "0.9.0").ShouldBe(0);
    }

    private static int Generate(string root, string sourceRoot, string version)
    {
        return Program.Main(["generate", sourceRoot, root, "--product-version", version]);
    }

    private static string Read(string root, string relativePath)
    {
        return File.ReadAllText(Path.Combine(root, relativePath));
    }
}
