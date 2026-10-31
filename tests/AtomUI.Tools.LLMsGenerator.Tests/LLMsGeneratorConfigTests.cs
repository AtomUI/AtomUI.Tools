using AtomUI.Tools.LLMsGenerator.Config;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class LLMsGeneratorConfigTests
{
    [Fact]
    public void ReaderLoadsProjectAndControlSetSettings()
    {
        var config = ReadTempConfig("""
        {
          "schemaVersion": 1,
          "projectId": "AtomUI.Tools.Fake",
          "displayName": "AtomUI Tools Fake Controls",
          "defaultLanguage": "cn",
          "languages": ["cn"],
          "visibility": {
            "default": "public",
            "included": ["public"],
            "excluded": ["internal", "private"]
          },
          "defaultPackage": "AtomUI.Fake.Controls",
          "defaultNamespace": "AtomUI.Fake.Controls",
          "defaultAxamlNamespace": "https://fake.atomui.net",
          "relatedDocs": [["控件文档规范", "https://example.com/docs"]],
          "forbiddenPatterns": [
            ["外部项目名", "Ant\\s+Design|ant\\.design|antd"],
            ["旧组件路径", "components/"]
          ],
          "controlSets": [
            {
              "id": "desktop",
              "platform": "desktop",
              "docsRoot": "docs/controls",
              "galleryRoot": "gallery",
              "sourceRoots": ["src"],
              "categoryOrder": ["general"]
            }
          ]
        }
        """);

        config.SchemaVersion.ShouldBe(1);
        config.ProjectId.ShouldBe("AtomUI.Tools.Fake");
        config.DisplayName.ShouldBe("AtomUI Tools Fake Controls");
        config.DefaultLanguage.ShouldBe("cn");
        config.Languages.ShouldBe(["cn"]);
        config.Visibility.Default.ShouldBe("public");
        config.Visibility.Included.ShouldBe(["public"]);
        config.Visibility.Excluded.ShouldBe(["internal", "private"]);
        config.DefaultPackage.ShouldBe("AtomUI.Fake.Controls");
        config.DefaultNamespace.ShouldBe("AtomUI.Fake.Controls");
        config.DefaultAxamlNamespace.ShouldBe("https://fake.atomui.net");
        config.RelatedDocs.Count.ShouldBe(1);
        config.RelatedDocs[0].ShouldBe(["控件文档规范", "https://example.com/docs"]);
        config.ForbiddenPatterns.Count.ShouldBe(2);
        config.ForbiddenPatterns[0].ShouldBe(["外部项目名", "Ant\\s+Design|ant\\.design|antd"]);
        config.ForbiddenPatterns[1].ShouldBe(["旧组件路径", "components/"]);
        config.ControlSets.Count.ShouldBe(1);
        config.ControlSets[0].Id.ShouldBe("desktop");
        config.ControlSets[0].Platform.ShouldBe("desktop");
        config.ControlSets[0].DocsRoot.ShouldBe("docs/controls");
        config.ControlSets[0].SourceRoots.ShouldBe(["src"]);
        config.ControlSets[0].CategoryOrder.ShouldBe(["general"]);
    }

    [Fact]
    public void ReaderRequiresDefaultFields()
    {
        Should.Throw<InvalidOperationException>(() => ReadTempConfig("""
        {
          "schemaVersion": 1,
          "projectId": "X",
          "displayName": "X",
          "defaultLanguage": "cn",
          "languages": ["cn"],
          "controlSets": [{ "id": "a", "platform": "desktop", "docsRoot": "docs" }]
        }
        """));
    }

    [Fact]
    public void ReaderRejectsSchemaVersionTwoAndThree()
    {
        Should.Throw<InvalidOperationException>(() => ReadTempConfig("""
        {
          "schemaVersion": 2,
          "projectId": "AtomUI.Desktop",
          "displayName": "AtomUI Desktop Controls",
          "defaultLanguage": "cn",
          "languages": ["cn"],
          "outputRoot": "docs/AI/generated/llms",
          "controlSets": [{ "id": "desktop", "platform": "desktop", "docsRoot": "docs/controls/desktop" }]
        }
        """));

        Should.Throw<InvalidOperationException>(() => ReadTempConfig("""
        {
          "schemaVersion": 3,
          "projectId": "X",
          "displayName": "X",
          "defaultLanguage": "cn",
          "languages": ["cn"],
          "controlSets": [{ "id": "a", "platform": "desktop", "docsRoot": "docs" }]
        }
        """));
    }

    [Fact]
    public void ReaderRejectsDefaultLanguageMissingFromLanguages()
    {
        Should.Throw<InvalidOperationException>(() => ReadTempConfig("""
        {
          "schemaVersion": 1,
          "projectId": "X",
          "displayName": "X",
          "defaultLanguage": "cn",
          "languages": ["en"],
          "defaultPackage": "P",
          "defaultNamespace": "N",
          "defaultAxamlNamespace": "https://x",
          "controlSets": [{ "id": "a", "platform": "desktop", "docsRoot": "docs" }]
        }
        """));
    }

    [Fact]
    public void CompileForbiddenPatternsBuildsLabelledIgnoreCaseRegexes()
    {
        var config = ReadTempConfig("""
        {
          "schemaVersion": 1,
          "projectId": "X",
          "displayName": "X",
          "defaultLanguage": "cn",
          "languages": ["cn"],
          "defaultPackage": "P",
          "defaultNamespace": "N",
          "defaultAxamlNamespace": "https://x",
          "forbiddenPatterns": [["外部项目名", "Ant\\s+Design"], ["旧组件路径", "components/"]],
          "controlSets": [{ "id": "a", "platform": "desktop", "docsRoot": "docs" }]
        }
        """);

        var patterns = LLMsGeneratorConfigReader.CompileForbiddenPatterns(config, "unused-path");

        patterns.Count.ShouldBe(2);
        patterns[0].Label.ShouldBe("外部项目名");
        patterns[0].Pattern.IsMatch("ANT DESIGN 风格").ShouldBeTrue();
        patterns[1].Label.ShouldBe("旧组件路径");
        patterns[1].Pattern.IsMatch("see components/button/index.md").ShouldBeTrue();
    }

    [Fact]
    public void ReaderRejectsMalformedForbiddenPatterns()
    {
        Should.Throw<InvalidOperationException>(() => ReadTempConfig(ConfigJsonWithForbiddenPatterns(@"[[""外部项目名""]]")));
        Should.Throw<InvalidOperationException>(() => ReadTempConfig(ConfigJsonWithForbiddenPatterns(@"[["""", ""antd""]]")));
        Should.Throw<InvalidOperationException>(() => ReadTempConfig(ConfigJsonWithForbiddenPatterns(@"[[""坏正则"", ""(""]]")));
    }

    private static string ConfigJsonWithForbiddenPatterns(string forbiddenPatternsJson)
    {
        return """
        {
          "schemaVersion": 1,
          "projectId": "X",
          "displayName": "X",
          "defaultLanguage": "cn",
          "languages": ["cn"],
          "defaultPackage": "P",
          "defaultNamespace": "N",
          "defaultAxamlNamespace": "https://x",
          "forbiddenPatterns": __FORBIDDEN__,
          "controlSets": [{ "id": "a", "platform": "desktop", "docsRoot": "docs" }]
        }
        """.Replace("__FORBIDDEN__", forbiddenPatternsJson);
    }

    private static LLMsGeneratorConfig ReadTempConfig(string json)
    {
        var directory = Directory.CreateTempSubdirectory("atomui-tools-llms-config-");
        try
        {
            var configPath = Path.Combine(directory.FullName, "llms.config.json");
            File.WriteAllText(configPath, json);
            return LLMsGeneratorConfigReader.Read(configPath);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }
}
