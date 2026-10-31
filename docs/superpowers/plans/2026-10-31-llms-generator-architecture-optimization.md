# LLMsGenerator 架构优化实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 落实已批准的架构优化设计——清理边界单一归属、生态内容禁匹规则配置化（schemaVersion 归 1）、generate/verify 编排统一，外加 SanitizeProjectId 归位与异常输出带类型。

**Architecture:** 配置层新增 `forbiddenPatterns`（`[标签, 正则]` 二元组）与编译入口 `CompileForbiddenPatterns`，作为 Verifier 内容校验与 Gallery 示例过滤的唯一禁匹来源；`IsGeneratedPath` 收敛为 `Writers/GeneratedPathRules` 单一实现；`Program` 抽共享编排 `ReadModels`，两条命令只保留写盘/比对尾段。

**Tech Stack:** .NET 10 控制台（纯 BCL，零 NuGet 依赖）；测试 xunit + Shouldly；测试命令统一 `dotnet test tests/AtomUI.Tools.LLMsGenerator.Tests/AtomUI.Tools.LLMsGenerator.Tests.csproj --framework net10.0`（下文简写 `dotnet test`，可加 `--filter "FullyQualifiedName~<类名>"` 跑单类）。

**Spec:** `docs/superpowers/specs/2026-10-31-llms-generator-architecture-optimization-design.md`

## Global Constraints

- **禁止 git commit / amend / rebase**：按用户全局规约，全部任务完成后统一交用户审查，审查通过并得到明确指令后才提交。每个任务以"全量测试绿"收尾，代替提交步骤。
- schemaVersion 仅接受 **1**，其他一律拒绝（fail-fast，带 configPath 上下文）。
- 禁匹规则语义：`RegexOptions.IgnoreCase | RegexOptions.Compiled`；配置为空/缺省 = 不做禁匹检查。
- 结构性检查保留不配置化：生成标记、语言后缀目录正则（`-[a-z][a-z]/(?:index|semantic)-[a-z][a-z]\.md`）、TODO/TBD 占位符。
- 代码风格：文件顶部 using、4 空格缩进、表达式体成员、`StringComparison.Ordinal` 显式比较（贴既有文件）。
- 测试风格：xunit `[Fact]` + Shouldly，fixture 经 `FixtureRepository`（不要直接拼 fixture 绝对路径）。
- `WarningsAsErrors: Nullable` 已开启——新代码必须可空安全。
- 文档语言：中文；docs 正式文档改动须与代码行为逐条对应，不留"将来补充"。

---

### Task 1: Config 层——schemaVersion 1 与 forbiddenPatterns

**Files:**
- Create: `src/AtomUI.Tools.LLMsGenerator/Config/LLMsForbiddenPattern.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Config/LLMsGeneratorConfig.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Config/LLMsGeneratorConfigReader.cs`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/fixtures/fake-repository/docs/AI/generated/llms.config.json`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/fixtures/fake-mobile-repository/docs/AI/generated/llms.config.json`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/LLMsGeneratorConfigTests.cs`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/FixtureRepository.cs`（新增 `CompileForbiddenPatterns` 辅助）

**Interfaces:**
- Consumes: 既有 `LLMsGeneratorConfig`、`LLMsGeneratorConfigReader.Read/Validate`。
- Produces（后续任务依赖，签名精确）:
  - `public sealed record LLMsForbiddenPattern(string Label, Regex Pattern)`（命名空间 `AtomUI.Tools.LLMsGenerator.Config`）
  - `public const int SupportedSchemaVersion = 1`（`LLMsGeneratorConfigReader` 上）
  - `public static IReadOnlyList<LLMsForbiddenPattern> CompileForbiddenPatterns(LLMsGeneratorConfig config, string configPath)`
  - `LLMsGeneratorConfig.ForbiddenPatterns`：`List<string[]>`，缺省空
  - `FixtureRepository.CompileForbiddenPatterns(string repositoryRoot)` → `IReadOnlyList<LLMsForbiddenPattern>`

- [ ] **Step 1: 写失败测试**（`LLMsGeneratorConfigTests.cs` 全量改写下列成员，其余保留）

把 `ReaderLoadsProjectAndControlSetSettings` 的 JSON 改为 schemaVersion 1 并加 forbiddenPatterns，断言新增：

```csharp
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
    // ……既有断言保留（ProjectId/DisplayName/…/CategoryOrder 全部不变）……
    config.ForbiddenPatterns.Count.ShouldBe(2);
    config.ForbiddenPatterns[0].ShouldBe(["外部项目名", "Ant\\s+Design|ant\\.design|antd"]);
    config.ForbiddenPatterns[1].ShouldBe(["旧组件路径", "components/"]);
}
```

新增三个测试：

```csharp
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
```

既有测试 `ReaderRequiresDefaultFields`、`ReaderRejectsDefaultLanguageMissingFromLanguages` 的 JSON 里 `"schemaVersion": 2` 全部改为 `"schemaVersion": 1`；删除旧 `ReaderRejectsLegacyAndUnsupportedSchemaVersions`（被上面的新测试取代）。

`FixtureRepository.cs` 新增（放在 `ReadConfig` 之后）：

```csharp
public static IReadOnlyList<Config.LLMsForbiddenPattern> CompileForbiddenPatterns(string repositoryRoot)
{
    var configPath = Path.Combine(repositoryRoot, "docs/AI/generated/llms.config.json");
    return LLMsGeneratorConfigReader.CompileForbiddenPatterns(ReadConfig(repositoryRoot), configPath);
}
```

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~LLMsGeneratorConfigTests"`
Expected: FAIL——v2 配置仍被接受（schemaVersion 断言）、`ForbiddenPatterns`/`CompileForbiddenPatterns` 不存在（编译错误）。注意：此步 fixture 尚未升级，其余测试类可能连带失败，属预期；只关注本类失败原因符合预期。

- [ ] **Step 3: 实现**

新建 `src/AtomUI.Tools.LLMsGenerator/Config/LLMsForbiddenPattern.cs`：

```csharp
using System.Text.RegularExpressions;

namespace AtomUI.Tools.LLMsGenerator.Config;

public sealed record LLMsForbiddenPattern(string Label, Regex Pattern);
```

`LLMsGeneratorConfig.cs` 在 `RelatedDocs` 属性后加：

```csharp
public List<string[]> ForbiddenPatterns { get; set; } = [];
```

`LLMsGeneratorConfigReader.cs`：文件头加 `using System.Text.RegularExpressions;`；类内加常量与编译入口；`Validate` 中版本检查改为 1 并追加一行校验禁匹（复用编译入口，丢弃结果）：

```csharp
public const int SupportedSchemaVersion = 1;

public static IReadOnlyList<LLMsForbiddenPattern> CompileForbiddenPatterns(
    LLMsGeneratorConfig config,
    string configPath)
{
    var patterns = new List<LLMsForbiddenPattern>();
    foreach (var entry in config.ForbiddenPatterns)
    {
        if (entry.Length != 2 || string.IsNullOrWhiteSpace(entry[0]) || string.IsNullOrWhiteSpace(entry[1]))
        {
            throw new InvalidOperationException(
                $"LLMS config '{configPath}' forbiddenPatterns entries must be non-empty [label, pattern] pairs.");
        }

        try
        {
            patterns.Add(new LLMsForbiddenPattern(
                entry[0],
                new Regex(entry[1], RegexOptions.IgnoreCase | RegexOptions.Compiled)));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException(
                $"LLMS config '{configPath}' forbiddenPatterns pattern for '{entry[0]}' is invalid: {exception.Message}");
        }
    }

    return patterns;
}
```

`Validate` 内：

```csharp
if (config.SchemaVersion != SupportedSchemaVersion)
{
    throw new InvalidOperationException(
        $"Unsupported LLMS config schemaVersion '{config.SchemaVersion}' in {configPath}.");
}

_ = CompileForbiddenPatterns(config, configPath);
```

fixture 配置升级：两个 `llms.config.json` 的 `"schemaVersion": 2` → `"schemaVersion": 1`；fake-repository 在 `relatedDocs` 之后加：

```json
  "forbiddenPatterns": [
    ["外部项目名", "Ant\\s+Design|ant\\.design|antd"],
    ["旧组件路径", "components/"]
  ],
```

fake-mobile-repository **不加** forbiddenPatterns（覆盖"未配置"路径）。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS（此时 ForbiddenPatterns 尚无消费方，行为不变；fixture schemaVersion 已同步所以旧测试不受影响）。

---

### Task 2: Verifier——内容禁匹配置驱动

**Files:**
- Modify: `src/AtomUI.Tools.LLMsGenerator/Verification/LLMsVerifier.cs`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/LLMsVerifierTests.cs`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/LLMsWriterTests.cs`（1 处调用点）

**Interfaces:**
- Consumes: Task 1 的 `LLMsForbiddenPattern`、`FixtureRepository.CompileForbiddenPatterns`。
- Produces（后续任务依赖，签名精确）:
  - `public static IReadOnlyList<string> ValidateGeneratedContent(string path, string content, IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)`
  - `public static IReadOnlyList<string> VerifyGeneratedFiles(string targetRoot, IReadOnlyList<GeneratedLLMsFile> expectedFiles, string projectId, IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)`
  - 诊断消息：`$"{path}: forbidden pattern matched ({label})."`

- [ ] **Step 1: 写失败测试**（`LLMsVerifierTests.cs`：删除 `GeneratedContentVerifierRejectsStalePathsPlaceholdersAndForbiddenNames`，改为下面两个；其余测试保留）

```csharp
[Fact]
public void GeneratedContentVerifierAppliesStructuralRulesWithoutConfiguredPatterns()
{
    var content = $"""
    # Broken

    Generated output contains components/button/index-cn.md.
    TODO: fill this in.
    {ForbiddenExternalName()}
    """;

    var diagnostics = LLMsVerifier.ValidateGeneratedContent(
        "AtomUI.Tools.Fake/controls/broken/index-cn.md", content, []);

    diagnostics.ShouldContain(diagnostic => diagnostic.Contains("generated marker", StringComparison.OrdinalIgnoreCase));
    diagnostics.ShouldContain(diagnostic => diagnostic.Contains("placeholder", StringComparison.OrdinalIgnoreCase));
    diagnostics.ShouldNotContain(diagnostic => diagnostic.Contains("forbidden pattern", StringComparison.OrdinalIgnoreCase));
}

[Fact]
public void GeneratedContentVerifierFlagsConfiguredForbiddenPatterns()
{
    var content = $"""
    # Broken

    Generated output contains components/button/index-cn.md.
    {ForbiddenExternalName()}
    """;

    var diagnostics = LLMsVerifier.ValidateGeneratedContent(
        "AtomUI.Tools.Fake/controls/broken/index-cn.md",
        content,
        FixtureRepository.CompileForbiddenPatterns(FixtureRepository.RootPath));

    diagnostics.ShouldContain(diagnostic => diagnostic.Contains("forbidden pattern matched (旧组件路径)", StringComparison.Ordinal));
    diagnostics.ShouldContain(diagnostic => diagnostic.Contains("forbidden pattern matched (外部项目名)", StringComparison.Ordinal));
}
```

既有 `GeneratedOutputVerifierRejectsStaleFilesOnDisk` 调用点补第 4 参 `[]`：

```csharp
var diagnostics = LLMsVerifier.VerifyGeneratedFiles(directory.FullName, [expected], "AtomUI.Tools.Fake", []);
```

`LLMsWriterTests.WriteFilesRoundTripsThroughVerify`（第 176 行）同样补 `[]`。

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~LLMsVerifierTests"`
Expected: 编译错误（签名不匹配）——即为失败证据。

- [ ] **Step 3: 实现**（`LLMsVerifier.cs`）

文件头加 `using AtomUI.Tools.LLMsGenerator.Config;`。删除 `ForbiddenExternalProjectRegex` 字段。`ValidateGeneratedContent` 改签名，删除 `components/` 两条检查，在占位符检查后加：

```csharp
foreach (var forbiddenPattern in forbiddenPatterns)
{
    if (forbiddenPattern.Pattern.IsMatch(content))
    {
        diagnostics.Add($"{path}: forbidden pattern matched ({forbiddenPattern.Label}).");
    }
}
```

`VerifyGeneratedFiles` 加第 4 参并传递：

```csharp
public static IReadOnlyList<string> VerifyGeneratedFiles(
    string targetRoot,
    IReadOnlyList<GeneratedLLMsFile> expectedFiles,
    string projectId,
    IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
{
    // ……
    diagnostics.AddRange(ValidateGeneratedContent(file.Path, file.Content, forbiddenPatterns));
    // ……
}
```

**注意：本任务不动 `IsGeneratedLLMsPath`（Task 4 处理）。** `Program.cs` 的两处 `VerifyGeneratedFiles` 调用点本步骤一并补 `LLMsGeneratorConfigReader.CompileForbiddenPatterns(config, configPath)`——`RunGenerate`/`RunVerify` 已有 `config`，`configPath` 需从 `Main` 传入：最小改法是把 `ReadConfigPath(args)` 的结果作为参数传入两个 Run 方法（`private static int RunGenerate(string sourceRoot, string targetRoot, LLMsGeneratorConfig config, string configPath)`，RunVerify 同理）。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 3: Gallery 禁匹配置化 + 删除 CategoryGalleryNames

**Files:**
- Modify: `src/AtomUI.Tools.LLMsGenerator/Reader/GalleryExampleReader.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Reader/ControlDocReader.cs`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/GalleryExampleReaderTests.cs`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/FixtureRepository.cs`

**Interfaces:**
- Consumes: Task 1 的 `LLMsForbiddenPattern`、`FixtureRepository.CompileForbiddenPatterns`。
- Produces:
  - `GalleryExampleReader.ReadMarkdown(string repositoryRoot, string galleryPath, string? targetControlType = null, IReadOnlyList<LLMsForbiddenPattern>? forbiddenPatterns = null)`——第 4 参 null/空 = 不过滤
  - `ControlDocReader.Read(string repositoryRoot, ControlDocumentInfo control, LLMsGeneratorConfig config, IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)` 与 `ReadAll` 同加第 4 参

- [ ] **Step 1: 写失败测试**（`GalleryExampleReaderTests.cs`）

既有 4 个测试的 `ReadMarkdown` 调用全部补第 4 参 `FixtureRepository.CompileForbiddenPatterns(FixtureRepository.RootPath)`（`ReaderReportsMissingGalleryDirectory` 用 `[]` 即可）。新增反向测试：

```csharp
[Fact]
public void ReaderKeepsBlockedExamplesWhenNoForbiddenPatternsConfigured()
{
    var markdown = GalleryExampleReader.ReadMarkdown(
        FixtureRepository.RootPath,
        "gallery/General/FakeControl",
        "FakeControl",
        []);

    markdown.ShouldContain("阻断示例");
    markdown.ShouldContain("fake-blocked");
}
```

（既有 `ReaderDropsExamplesWithBlockedTerms` 断言 `ShouldNotContain("fake-blocked")` 保留，验证配置驱动丢弃仍然生效。）

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~GalleryExampleReaderTests"`
Expected: 编译错误（第 4 参不存在）。

- [ ] **Step 3: 实现**

`GalleryExampleReader.cs`：
1. 文件头加 `using AtomUI.Tools.LLMsGenerator.Config;`
2. `ReadMarkdown` 加第 4 参；第 42 行 `.Where(IsPublicDocumentationExample)` 改为 `.Where(example => IsPublicDocumentationExample(example, forbiddenPatterns))`
3. `IsPublicDocumentationExample` 加参，其中 `ContainsBlockedTerm` 两处调用改为：

```csharp
if (MatchesForbiddenPatterns(example.Axaml, forbiddenPatterns) ||
    MatchesForbiddenPatterns(example.Title, forbiddenPatterns))
{
    return false;
}
```

4. 删除 `SanitizeValue`、`ContainsBlockedTerm`、`BlockedTermRegex`；`ReplaceGalleryResources` 中 `EscapeXmlAttribute(SanitizeValue(value))` → `EscapeXmlAttribute(value)`；`ResolveGalleryResource` 中 `return SanitizeValue(value);` → `return value;`
5. 新增：

```csharp
private static bool MatchesForbiddenPatterns(
    string value,
    IReadOnlyList<LLMsForbiddenPattern>? forbiddenPatterns)
{
    return forbiddenPatterns is not null &&
           forbiddenPatterns.Any(pattern => pattern.Pattern.IsMatch(value));
}
```

`ControlDocReader.cs`：
1. `Read`/`ReadAll` 加第 4 参 `IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns`（文件头加 `using AtomUI.Tools.LLMsGenerator.Config;`）
2. 第 121 行 `GalleryExampleReader.ReadMarkdown(repositoryRoot, galleryPath, displayName)` → `GalleryExampleReader.ReadMarkdown(repositoryRoot, galleryPath, displayName, forbiddenPatterns)`
3. 删除 `CategoryGalleryNames` 字典（第 11-22 行）；`FindGalleryPath` 中 `CategoryGalleryNames.GetValueOrDefault(control.Category, ToPascalName(control.Category))` → `ToPascalName(control.Category)`

`FixtureRepository.ReadModels` 改为传禁匹：

```csharp
public static IReadOnlyList<ControlDocModel> ReadModels(string repositoryRoot)
{
    var configPath = Path.Combine(repositoryRoot, "docs/AI/generated/llms.config.json");
    var config = LLMsGeneratorConfigReader.Read(configPath);
    var forbiddenPatterns = LLMsGeneratorConfigReader.CompileForbiddenPatterns(config, configPath);
    return ControlDocReader.ReadAll(repositoryRoot, DiscoverControls(repositoryRoot), config, forbiddenPatterns);
}
```

源侧 `Program.cs` 的 `ReadModels`（第 118-122 行）调用点补第 4 参 `LLMsGeneratorConfigReader.CompileForbiddenPatterns(config, configPath)`（Task 5 会重构这里，先保证编译）。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS（含 `ControlDocReaderTests` 既有 Gallery 断言——`gallery/General/FakeControl` 路径由 PascalCase 回退继续命中，证明字典删除行为等价）。

---

### Task 4: GeneratedPathRules——清理边界单一归属

**Files:**
- Create: `src/AtomUI.Tools.LLMsGenerator/Writers/GeneratedPathRules.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsDocumentationWriter.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Verification/LLMsVerifier.cs`
- Test: `tests/AtomUI.Tools.LLMsGenerator.Tests/LLMsWriterTests.cs`

**Interfaces:**
- Produces: `internal static class GeneratedPathRules { public static bool IsGeneratedPath(string path, string projectId); }`（命名空间 `AtomUI.Tools.LLMsGenerator.Writers`）

- [ ] **Step 1: 写失败测试**（`LLMsWriterTests.cs` 新增；这是一致性锁定测试——同一谓词同时驱动 verify 报 stale 与 generate 清理）

```csharp
[Fact]
public void PruneAndVerifyShareTheGeneratedPathBoundary()
{
    var targetRoot = FixtureRepository.CreateTempTargetRoot();
    try
    {
        var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
        var projectId = LLMsDocumentationWriter.SanitizeProjectId(config.ProjectId);
        var files = LLMsDocumentationWriter.WriteAll(FixtureRepository.ReadModels(FixtureRepository.RootPath), config);

        LLMsDocumentationWriter.WriteFiles(targetRoot, files, projectId);
        LLMsRepositoryIndexWriter.Write(targetRoot);

        var foreignPath = Path.Combine(targetRoot, "AtomUI.Tools.Fake/controls/fake-control/foreign-index-cn.md");
        File.WriteAllText(foreignPath, "foreign");

        LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, projectId, [])
                    .ShouldContain(diagnostic => diagnostic.Contains("foreign-index-cn.md", StringComparison.Ordinal));

        LLMsDocumentationWriter.WriteFiles(targetRoot, files, projectId);

        File.Exists(foreignPath).ShouldBeFalse();
        LLMsVerifier.VerifyGeneratedFiles(targetRoot, files, projectId, []).ShouldBeEmpty();
    }
    finally
    {
        Directory.Delete(targetRoot, recursive: true);
    }
}
```

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~LLMsWriterTests.PruneAndVerifyShareTheGeneratedPathBoundary"`
Expected: PASS（现状两份拷贝恰好一致，锁定测试先绿作为基线；本任务的价值在防未来分叉）。若 FAIL 说明两份拷贝已经分叉——停下报告，按现状差异重新评估。

- [ ] **Step 3: 实现**

新建 `src/AtomUI.Tools.LLMsGenerator/Writers/GeneratedPathRules.cs`（两份私有拷贝的原样合并）：

```csharp
namespace AtomUI.Tools.LLMsGenerator.Writers;

internal static class GeneratedPathRules
{
    public static bool IsGeneratedPath(string path, string projectId)
    {
        var relativeToProject = path.StartsWith($"{projectId}/", StringComparison.Ordinal)
            ? path[(projectId.Length + 1)..]
            : path;
        return relativeToProject is "llms.txt" ||
               (relativeToProject.StartsWith("llms-full-", StringComparison.Ordinal) &&
                relativeToProject.EndsWith(".txt", StringComparison.Ordinal)) ||
               (relativeToProject.StartsWith("llms-semantic-", StringComparison.Ordinal) &&
                relativeToProject.EndsWith(".md", StringComparison.Ordinal)) ||
               relativeToProject.StartsWith("controls/", StringComparison.Ordinal);
    }
}
```

`LLMsDocumentationWriter.cs`：`PruneStaleGeneratedFiles` 第 66 行 `IsGeneratedLLMsPath(relativePath, projectId)` → `GeneratedPathRules.IsGeneratedPath(relativePath, projectId)`，删除私有 `IsGeneratedLLMsPath`（第 88-99 行）。
`LLMsVerifier.cs`：第 114 行同样替换，删除其私有 `IsGeneratedLLMsPath`（第 139-150 行）。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 5: Program 编排统一 + SanitizeProjectId 归位 + 异常输出带类型

**Files:**
- Modify: `src/AtomUI.Tools.LLMsGenerator/Catalog/ControlInventory.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsDocumentationWriter.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Program.cs`（本文件重点重构）
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/FixtureRepository.cs`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/LLMsWriterTests.cs`
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/ProgramTests.cs`

**Interfaces:**
- Produces: `ControlInventory.SanitizeProjectId(string projectId)`（自 `LLMsDocumentationWriter` 迁移，Writer 上的同名方法删除）；`Program` 内私有共享编排 `ReadModels`（发现→缺失检查→读取→ValidateSource）。

- [ ] **Step 1: 写失败测试**（`ProgramTests.cs` 新增两个）

```csharp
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
```

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~ProgramTests"`
Expected: `GenerateAndVerifyReportMissingSourceDocuments` FAIL（现状 generate 抛 `FileNotFoundException` 被 catch 后返回 1，verify 同样——测试对退出码断言可能侥幸通过；判定标准看 `TopLevelErrorsIncludeExceptionTypeName` 是否只输出消息不含类型名。若前者侥幸绿，用临时把 changelog 改名后观察 stderr 无 "Missing source document" 确认行为缺口，再继续）。

- [ ] **Step 3: 实现**

`ControlInventory.cs` 类内新增（自 Writer 迁移）：

```csharp
public static string SanitizeProjectId(string projectId)
{
    return string.Join("-", projectId.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
}
```

`LLMsDocumentationWriter.cs`：删除 `SanitizeProjectId` 方法；文件头加 `using AtomUI.Tools.LLMsGenerator.Catalog;`；`WriteAll` 第 17 行 `SanitizeProjectId(config.ProjectId)` → `ControlInventory.SanitizeProjectId(config.ProjectId)`。

`Program.cs` 重构为共享编排（完整目标形态）：

```csharp
private static int Main(string[] args)
{
    // ……参数解析、PrintUsage、sourceRoot/targetRoot/configPath 解析保持不变……
    try
    {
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

private static void PrintDiagnostics(IEnumerable<string> diagnostics)
{
    foreach (var diagnostic in diagnostics)
    {
        Console.Error.WriteLine(diagnostic);
    }
}
```

`DiscoverControls`（第 124-136 行）内 `LLMsDocumentationWriter.SanitizeProjectId` → `ControlInventory.SanitizeProjectId`；删除旧 `ReadModels`（第 118-122 行）。

调用点同步：`FixtureRepository.DiscoverControls` 第 23 行与 `LLMsWriterTests.GenerateInto` 第 239 行的 `LLMsDocumentationWriter.SanitizeProjectId` → `ControlInventory.SanitizeProjectId`（后者文件头补 `using AtomUI.Tools.LLMsGenerator.Catalog;`）。Task 4 的 `PruneAndVerifyShareTheGeneratedPathBoundary` 测试里的 `LLMsDocumentationWriter.SanitizeProjectId` 同步改。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 6: 文档同步

**Files:**
- Modify: `docs/reference/llms/config-schema.md`
- Modify: `docs/reference/llms/source-contract.md`
- Modify: `docs/reference/llms/repository-layout.md`
- Modify: `docs/tools/llms-generator/overview.md`
- Modify: `README.nuget.md`

**Interfaces:**
- Consumes: Task 1-5 的最终行为。
- Produces: 与代码一致的正式契约文档（`superpowers/specs` 设计文档不改）。

- [ ] **Step 1: `config-schema.md`**

1. 示例 JSON：`"schemaVersion": 2` → `"schemaVersion": 1`，并在 `relatedDocs` 后插入：

```json
  "forbiddenPatterns": [
    ["外部项目名", "Ant\\s+Design|ant\\.design|antd"],
    ["旧组件路径", "components/"]
  ],
```

2. 字段语义表 `relatedDocs` 行后加一行：

```markdown
| `forbiddenPatterns` | 可选；`[标签, 正则]` 二元组列表，生成内容与 Gallery 示例的禁匹规则（IgnoreCase 正则）；缺省为空即不做禁匹检查 |
```

3. "schemaVersion 演进"一节整表替换为：

```markdown
| 版本 | 语义 |
| --- | --- |
| 1 | 当前格式（工具发布前起点）：输出位置由命令行目标库根决定；`defaultPackage`、`defaultNamespace`、`defaultAxamlNamespace` 必填；`relatedDocs`、`forbiddenPatterns` 可选 |

工具未发布前 schemaVersion 1 为唯一支持版本，其他版本读取即失败。发布后不兼容变化必须递增
`schemaVersion` 并在本表登记；可选字段的新增若不改变既有配置语义，在当前版本行内登记。
```

- [ ] **Step 2: `source-contract.md`**

Gallery 定位规则第二条改为：

```markdown
- 未声明时按 `galleryRoot/PascalCase(类别名)/<控件目录名>` 自动查找，目录名匹配 PascalCase(控件名)、
  displayName、去横线名三者之一；
```

示例内容契约的过滤条目改为：

```markdown
- 示例过滤：非空、长度与行数上限（6000 字符 / 80 行）、标题或 AXAML 命中配置 `forbiddenPatterns`
  的整例丢弃；AXAML 不含 `ShowCase` 或 `gallery:` 字面量；每控件最多 4 例。
```

- [ ] **Step 3: `repository-layout.md`**

"生成内容校验规则"段替换为：

```markdown
生成内容校验规则：

- 生成文件含生成标记；不含旧目录形态路径（`-[a-z][a-z]/(index|semantic)-...`）；不含 `TODO`/`TBD`
  占位整词。
- 配置 `forbiddenPatterns` 声明的禁匹规则（`[标签, 正则]`，IgnoreCase）：生成内容命中即校验失败，
  诊断携带规则标签；Gallery 示例标题或 AXAML 命中则整例丢弃。未声明时不做禁匹检查。
```

- [ ] **Step 4: `tools/llms-generator/overview.md` 与 `README.nuget.md`**

overview.md：
1. 模块表 `Config` 行改为"读取和校验 `llms.config.json`（schemaVersion 1，其他版本拒绝）；编译 `forbiddenPatterns` 禁匹规则"。
2. 诊断一节：源侧特征保持，生成侧补充 `forbidden pattern matched (<标签>)` 特征（原"外部项目名"检查已配置化）。
3. 维护不变量加一条："内容禁匹规则由源项目配置声明（`forbiddenPatterns`），生成器不内置任何生态专属禁词。"

README.nuget.md 第 37 行：`（schemaVersion 2）` → `（schemaVersion 1）`。

- [ ] **Step 5: 跑全量测试确认绿（文档改动不破坏构建）**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 7: 收尾验证（verification-before-completion）

- [ ] **Step 1: 全量测试**

Run: `dotnet test`
Expected: 全部 PASS，无跳过。

- [ ] **Step 2: fixture 端到端**

```bash
TARGET=$(mktemp -d)
dotnet run --project src/AtomUI.Tools.LLMsGenerator/AtomUI.Tools.LLMsGenerator.csproj -- \
  generate tests/AtomUI.Tools.LLMsGenerator.Tests/fixtures/fake-repository "$TARGET"
dotnet run --project src/AtomUI.Tools.LLMsGenerator/AtomUI.Tools.LLMsGenerator.csproj -- \
  generate tests/AtomUI.Tools.LLMsGenerator.Tests/fixtures/fake-mobile-repository "$TARGET"
dotnet run --project src/AtomUI.Tools.LLMsGenerator/AtomUI.Tools.LLMsGenerator.csproj -- \
  verify tests/AtomUI.Tools.LLMsGenerator.Tests/fixtures/fake-repository "$TARGET"
echo "hand edit" >> "$TARGET/AtomUI.Tools.Fake/controls/fake-control/index-cn.md"
dotnet run --project src/AtomUI.Tools.LLMsGenerator/AtomUI.Tools.LLMsGenerator.csproj -- \
  verify tests/AtomUI.Tools.LLMsGenerator.Tests/fixtures/fake-repository "$TARGET"; echo "exit=$?"
rm -rf "$TARGET"
```

Expected: 两个 generate 退出 0；verify 退出 0；篡改后 verify 退出 1 且诊断含 "generated file is stale"。

- [ ] **Step 3: 交付审查**

汇总改动清单与验证证据交用户审查；**不执行任何 git 提交**，等待用户明确指令。
