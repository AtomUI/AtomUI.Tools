# LLMS 标准化 P1 实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 让生成器按「产品 / 精确版本」产出符合 llms.txt 标准的三层索引、full/small/semantic 聚合与三级 manifest，并以不可变版本目录写入共享 LLMS 库（单语言）。

**Architecture:** 新增 `Versioning`（SemVer 与 latest/历史选择）、`Localization`（cn/en 固定文案与章节标题）、`Catalog/LLMsPaths`（全部产物路径形态的唯一来源）。版本目录内文件（控件文档、版本索引、聚合、版本级 manifest）由源文档在内存生成；产品入口、产品级 manifest、库根索引与库级 manifest 只从磁盘上的各级 manifest 扫描重建，不读源文档。Verifier 增加 llms.txt 结构、链接可达与 manifest 完整性检查。

**Tech Stack:** .NET 10 控制台（纯 BCL，零 NuGet 依赖）；JSON 读写用 `System.Text.Json` 的 `Utf8JsonWriter` / `JsonDocument`；测试 xunit + Shouldly；测试命令统一 `dotnet test tests/AtomUI.Tools.LLMsGenerator.Tests/AtomUI.Tools.LLMsGenerator.Tests.csproj --framework net10.0`（下文简写 `dotnet test`，可加 `--filter "FullyQualifiedName~<类名>"` 跑单类）。

**Spec:** `docs/superpowers/specs/2026-10-30-llms-standard-library-design.md`；正式契约（实现必须逐条符合）：
`docs/reference/llms/repository-layout.md`、`docs/reference/llms/manifest-schema.md`、`docs/reference/llms/config-schema.md`、
`docs/reference/llms/source-contract.md`、`docs/tools/llms-generator/overview.md`。

## Global Constraints

- **禁止 git commit / amend / rebase**：全部任务完成后统一交用户审查，得到明确指令后才提交。每个任务以「全量测试绿」收尾，代替提交步骤。
- 开工前工作区含上一轮架构优化的未提交改动，本计划在其之上进行，不得回退这些改动。
- P1 只支持单语言：`languages` 必须恰为 `[defaultLanguage]`；多语言译本读取属于 P2，不在本计划。
- 配置与 manifest 的 `schemaVersion` 都只接受 **1**。
- 产品版本：SemVer 2.0，拒绝 `v` 前缀与 `+build`；版本目录名即版本原文。
- 产物确定性：不写生成时间；所有生成文本 LF 换行、以单个 `\n` 结尾；manifest 为 UTF-8 无 BOM、2 空格缩进、中文不转义（`JavaScriptEncoder.UnsafeRelaxedJsonEscaping`）、`JsonWriterOptions.NewLine = "\n"`。
- 哈希：内容 `ReplaceLineEndings("\n")` 后的 UTF-8 字节 SHA-256，小写十六进制。
- 路径形态只在 `LLMsPaths` 中拼接；其他类不得手写 `"/controls/"`、`"llms-full-"` 等路径片段。
- 代码风格：文件顶部 using、4 空格缩进、`StringComparison.Ordinal` 显式比较、`WarningsAsErrors: Nullable`（贴既有文件）。
- 测试风格：xunit `[Fact]` + Shouldly，fixture 经 `FixtureRepository`；临时目录用 `FixtureRepository.CreateTempTargetRoot()` 并在 `finally` 删除。
- cn 输出中既有的中文固定文案保持逐字不变（只是从 Writer 字面量迁移到 `LLMsLanguage`），避免无意改动产物。

## Review Focus

- 控件显示名含 `[`、`]` 时，llms.txt 链接文本必须转义为 `\[`、`\]`，否则参考解析器切错链接 → Task 6 测试 `LinkTextEscapesBrackets`。
- 库根存在非生成内容（`README.md`、`LICENSE`、`.github/`、无 manifest 的目录）时，重建与清理必须完全忽略它们 → Task 8 测试 `LibraryRebuildIgnoresNonProductEntries`。
- 版本目录存在但不完整（上次生成中途失败、无 manifest）时，仍视为已发布，无 `--force` 拒绝写入 → Task 5 测试 `PartialVersionDirectoryStillCountsAsPublished`。
- 库在 Windows 以 CRLF 检出时，manifest 哈希校验与 verify 仍通过 → Task 9 测试 `ManifestIntegrityIgnoresLineEndings`。
- 产品目录下出现非 SemVer 目录（如 `draft`、`6.1`）时，产品重建忽略该目录且不崩溃 → Task 8 测试 `ProductRebuildIgnoresNonVersionDirectories`。

---

### Task 1: Versioning——SemVer 解析与版本选择

**Files:**
- Create: `src/AtomUI.Tools.LLMsGenerator/Versioning/ProductVersion.cs`
- Create: `src/AtomUI.Tools.LLMsGenerator/Versioning/VersionSelector.cs`
- Test: `tests/AtomUI.Tools.LLMsGenerator.Tests/VersioningTests.cs`

**Interfaces:**
- Consumes: 无。
- Produces（命名空间 `AtomUI.Tools.LLMsGenerator.Versioning`）:
  - `public sealed class ProductVersion : IComparable<ProductVersion>, IEquatable<ProductVersion>`
    - `int Major`、`int Minor`、`int Patch`、`IReadOnlyList<string> Prerelease`、`bool IsPrerelease`、`string MajorMinor`（如 `"6.1"`）
    - `static ProductVersion Parse(string text)`：非法时抛 `FormatException("'<text>' is not a valid product version.")`
    - `static bool TryParse(string? text, [NotNullWhen(true)] out ProductVersion? version)`
    - `ToString()` 返回原文；`CompareTo` 按 SemVer 2.0 §11 优先级
  - `public static class VersionSelector`
    - `static ProductVersion? SelectLatest(IEnumerable<ProductVersion> versions)`：最高正式版；无正式版时最高预发布；空集合返回 `null`
    - `static IReadOnlyList<ProductVersion> SelectHistory(IEnumerable<ProductVersion> versions, ProductVersion latest)`：每个 `MajorMinor` 取最高版本（含预发布），排除与 `latest` 同 `MajorMinor` 的系列，按优先级降序

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void ParsesReleaseAndPrerelease()
{
    var v = ProductVersion.Parse("6.2.0-beta.1");
    (v.Major, v.Minor, v.Patch).ShouldBe((6, 2, 0));
    v.Prerelease.ShouldBe(["beta", "1"]);
    v.IsPrerelease.ShouldBeTrue();
    v.MajorMinor.ShouldBe("6.2");
    v.ToString().ShouldBe("6.2.0-beta.1");
}

[Theory]
[InlineData("v6.1.4")] [InlineData("6.1")] [InlineData("6.1.4+build.5")] [InlineData("06.1.4")]
[InlineData("6.1.4-")] [InlineData("6.1.4-beta.01")] [InlineData("")] [InlineData("6.1.4 ")]
public void RejectsInvalidVersions(string text)
{
    ProductVersion.TryParse(text, out _).ShouldBeFalse();
    Should.Throw<FormatException>(() => ProductVersion.Parse(text)).Message.ShouldContain("is not a valid product version");
}

[Fact] public void OrdersBySemVerPrecedence()
{
    string[] ordered = ["1.0.0-alpha", "1.0.0-alpha.1", "1.0.0-alpha.beta", "1.0.0-beta",
                        "1.0.0-beta.2", "1.0.0-beta.11", "1.0.0-rc.1", "1.0.0", "1.0.1", "1.10.0"];
    ordered.Reverse().Select(ProductVersion.Parse).Order().Select(v => v.ToString()).ShouldBe(ordered);
}

[Fact] public void LatestPrefersReleaseOverPrerelease()
{
    VersionSelector.SelectLatest(Parse("6.1.3", "6.1.4", "6.2.0-beta.1"))!.ToString().ShouldBe("6.1.4");
    VersionSelector.SelectLatest(Parse("6.2.0-beta.1", "6.2.0-beta.2"))!.ToString().ShouldBe("6.2.0-beta.2");
    VersionSelector.SelectLatest([]).ShouldBeNull();
}

[Fact] public void HistoryListsHighestPerMinorExcludingLatestSeries()
{
    var versions = Parse("5.3.1", "5.3.2", "6.0.8", "6.0.9", "6.1.3", "6.1.4", "6.2.0-beta.1");
    VersionSelector.SelectHistory(versions, ProductVersion.Parse("6.1.4"))
                   .Select(v => v.ToString()).ShouldBe(["6.2.0-beta.1", "6.0.9", "5.3.2"]);
}
```

（`Parse(params string[])` 为测试类内私有辅助。）

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~VersioningTests"`
Expected: 编译失败（`ProductVersion` 未定义）。

- [ ] **Step 3: 实现 `ProductVersion` 与 `VersionSelector`**

用一个 `[GeneratedRegex]` 匹配 SemVer 核心与预发布（数字标识不允许前导零），不支持 build metadata；`Equals`/`GetHashCode` 基于优先级相等（预发布标识逐个序数比较）。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 2: Localization——固定文案与章节 ID

**Files:**
- Create: `src/AtomUI.Tools.LLMsGenerator/Localization/LLMsLanguage.cs`
- Create: `src/AtomUI.Tools.LLMsGenerator/Localization/LLMsLanguages.cs`
- Create: `src/AtomUI.Tools.LLMsGenerator/Localization/LLMsSectionIds.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsControlWriter.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsSemanticWriter.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsIndexWriter.cs`、`LLMsAggregateWriter.cs`、`LLMsRepositoryIndexWriter.cs`（只替换生成标记引用）
- Modify: `src/AtomUI.Tools.LLMsGenerator/Verification/LLMsVerifier.cs`（生成标记检查）
- Delete: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsWriterConstants.cs`
- Test: `tests/AtomUI.Tools.LLMsGenerator.Tests/LocalizationTests.cs`；Modify `LLMsWriterTests.cs`

**Interfaces:**
- Consumes: 既有 `ControlDocModel.Language`。
- Produces（命名空间 `AtomUI.Tools.LLMsGenerator.Localization`）:
  - `public static class LLMsSectionIds`：`const string` 字段 `Overview="overview"`、`Package="package"`、`Usage="usage"`、`Api="api"`、`Events="events"`、`Examples="examples"`、`State="state"`、`Theme="theme"`、`Aot="aot"`、`Source="source"`、`Related="related"`，语义 `SemanticParts="semantic-parts"`、`AbstractAxaml="abstract-axaml"`、`Composition="composition"`、`TemplateParts="template-parts"`、`PseudoClasses="pseudo-classes"`、`StateFlow="state-flow"`、`ThemeBoundaries="theme-boundaries"`、`Customization="customization"`；`IReadOnlyList<string> IndexOrder`、`SemanticOrder`；`IReadOnlyDictionary<string,string> SemanticTitles`（ID→英文标题，取自 `repository-layout.md` 语义章节表）。
  - `public sealed class LLMsLanguage`：`string Code`、`string GeneratedMarker`（不含 `> ` 前缀）、`string SummaryKey`、`int SummaryMaxLength`、`string GalleryCulture`、`IReadOnlyDictionary<string,string> IndexSectionTitles`（ID→标题）、`string SemanticTitleFormat`（`"{0} 语义结构"` / `"{0} Semantic Structure"`），以及 Writer 所需的全部固定文案属性（见 Step 3）。
  - `public static class LLMsLanguages`：`IReadOnlyList<string> SupportedCodes`（`["cn","en"]`）、`bool IsSupported(string code)`、`LLMsLanguage Get(string code)`（不支持时抛 `InvalidOperationException("Unsupported language '<code>'.")`）、`string? SectionIdForTitle(LLMsLanguage language, string title)`（index 标题或语义标题→ID，未知返回 `null`）。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void BuiltInLanguagesCoverEveryIndexSection()
{
    foreach (var code in LLMsLanguages.SupportedCodes)
        LLMsLanguages.Get(code).IndexSectionTitles.Keys.ShouldBe(LLMsSectionIds.IndexOrder, ignoreOrder: true);
}

[Fact] public void PinnedTitlesAndMarkersMatchContract()
{
    var cn = LLMsLanguages.Get("cn"); var en = LLMsLanguages.Get("en");
    cn.IndexSectionTitles[LLMsSectionIds.Theme].ShouldBe("主题与 Design Token");
    en.IndexSectionTitles[LLMsSectionIds.Package].ShouldBe("Package and Namespaces");
    cn.GeneratedMarker.ShouldStartWith("生成产物：由源文档生成，不要手工编辑。");
    en.GeneratedMarker.ShouldStartWith("Generated file: produced from source documents, do not edit by hand.");
    (cn.SummaryKey, cn.SummaryMaxLength, cn.GalleryCulture).ShouldBe(("摘要", 80, "zh-CN"));
    (en.SummaryKey, en.SummaryMaxLength, en.GalleryCulture).ShouldBe(("Summary", 160, "en-US"));
    Should.Throw<InvalidOperationException>(() => LLMsLanguages.Get("jp")).Message.ShouldContain("Unsupported language 'jp'");
}

[Fact] public void EnglishProjectWritersUseEnglishHeadingsAndMarker()   // LLMsWriterTests 新增
{
    var model = FixtureRepository.ReadModels(FixtureRepository.MobileRootPath).Single();
    var index = LLMsControlWriter.Write(model);
    index.ShouldContain("\n## Overview\n");
    index.ShouldContain("\n## Package and Namespaces\n");
    index.ShouldNotContain("## 概述");
    index.ShouldContain("> Generated file:");
    LLMsSemanticWriter.Write(model).ShouldStartWith($"# {model.DisplayName} Semantic Structure\n");
}
```

另：`PerControlWritersProduceContractHeadings`（cn）保持原断言不变，作为 cn 输出不回归的锁定。

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~LocalizationTests|FullyQualifiedName~LLMsWriterTests"`
Expected: 编译失败（`LLMsLanguages` 未定义）。

- [ ] **Step 3: 实现**

- cn 的全部固定文案取 `LLMsControlWriter`、`LLMsSemanticWriter` 现有中文字面量原文（章节标题、`项/值` 表头与 `NuGet 包` 等行标签、空章节说明、事件兜底句、示例引言、`Token 来源：`、`Token 边界：`、`维护不变量：`、抽象结构与组合模型兜底句、相关文档各行标签）；en 为对应英文译文，章节标题与生成标记按 `repository-layout.md` 原文。
- `LLMsControlWriter.Write(ControlDocModel)` 与 `LLMsSemanticWriter.Write(ControlDocModel)` 签名不变，内部 `LLMsLanguages.Get(model.Language)` 取文案；index 章节按 `LLMsSectionIds.IndexOrder` 输出。
- `BuildUsageSection`、`BuildEventsSection` 对源文档的中文关键词匹配（`典型使用场景`、`事件`、`命令`）保持不变——它们解析源文档，不是输出文案。
- 生成标记统一写为 `"> " + language.GeneratedMarker`；索引与聚合暂用默认语言标记（Task 6 重写它们）。
- `LLMsVerifier.ValidateGeneratedContent` 改为：内容包含任一内置语言的 `GeneratedMarker` 即通过。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS（既有 cn 断言不变）。

---

### Task 3: Config——description、categories 与语言约束

**Files:**
- Modify: `src/AtomUI.Tools.LLMsGenerator/Config/LLMsGeneratorConfig.cs`
- Create: `src/AtomUI.Tools.LLMsGenerator/Config/LLMsCategoryConfig.cs`（含 `LLMsCategoryConfigConverter`）
- Modify: `src/AtomUI.Tools.LLMsGenerator/Config/LLMsGeneratorConfigReader.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Catalog/ControlInventory.cs`（排序改读 `Categories`）
- Modify: 两个 fixture `llms.config.json`
- Test: `tests/AtomUI.Tools.LLMsGenerator.Tests/LLMsGeneratorConfigTests.cs`

**Interfaces:**
- Consumes: `LLMsLanguages.IsSupported`（Task 2）。
- Produces:
  - `LLMsGeneratorConfig.Description`：`Dictionary<string,string>`（语言→描述）
  - `LLMsControlSetConfig.Categories`：`List<LLMsCategoryConfig>`；删除 `CategoryOrder`
  - `public sealed class LLMsCategoryConfig { string Id; Dictionary<string,string> Titles; }`，类上 `[JsonConverter(typeof(LLMsCategoryConfigConverter))]`，从 `["general", {"cn": "通用"}]` 读取；形态错误抛 `JsonException("categories entries must be [id, {language: title}] pairs.")`
  - `string LLMsGeneratorConfig.GetCategoryTitle(string categoryId, string language)`：按 `ControlSets` 顺序找第一个声明该分类的标题，找不到返回 `categoryId`

- [ ] **Step 1: 写失败测试**（`LLMsGeneratorConfigTests` 新增；沿用该类既有的「写临时配置 → Read」辅助）

```csharp
[Fact] public void RejectsMissingDescriptionForLanguage()        // description: {} → 消息含 "lacks description for language 'cn'"
[Fact] public void RejectsCategoryWithoutTitleForLanguage()      // ["general", {"en":"General"}] 且 languages=[cn] → "category 'general' lacks category title for language 'cn'"
[Fact] public void RejectsUnsupportedLanguage()                  // defaultLanguage=jp, languages=[jp] → "unsupported language 'jp'"
[Fact] public void RejectsMultipleLanguagesInP1()                // languages=[cn,en] → "languages must contain only defaultLanguage"
[Fact] public void RejectsMalformedCategoryEntry()               // ["general"] → InvalidOperationException 包装 JsonException，消息含 "[id, {language: title}]"
[Fact] public void ReadsCategoriesAndResolvesTitles()
{
    var config = FixtureRepository.ReadConfig(FixtureRepository.RootPath);
    config.ControlSets[0].Categories.Single().Id.ShouldBe("general");
    config.GetCategoryTitle("general", "cn").ShouldBe("通用");
    config.GetCategoryTitle("unknown-dir", "cn").ShouldBe("unknown-dir");
    config.Description["cn"].ShouldBe("AtomUI Tools 合成测试产品。");
}
```

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~LLMsGeneratorConfigTests"`
Expected: 编译失败（`Categories` 未定义）。

- [ ] **Step 3: 实现**

- Reader 校验顺序：schemaVersion → languages 非空且含 defaultLanguage → 每种语言 `IsSupported`（`unsupported language '<x>'`）→ `languages.Count == 1`（`languages must contain only defaultLanguage until multi-language generation is supported`）→ `description` 覆盖每种语言（`lacks description for language '<x>'`）→ 每个分类标题覆盖每种语言 → 既有字段校验。`JsonException` 在 `Read` 中包装为带 configPath 的 `InvalidOperationException`。
- `ControlInventory.GetOrderedCategories` 改为接收 `controlSet.Categories.Select(c => c.Id)`，未声明分类排在后面的规则不变。
- fixture 迁移：`fake-repository` → `"description": {"cn": "AtomUI Tools 合成测试产品。"}`、`"categories": [["general", {"cn": "通用"}]]`；`fake-mobile-repository` → `"description": {"en": "AtomUI Tools synthetic mobile product."}`、`"categories": [["general", {"en": "General"}]]`；删除两者的 `categoryOrder`。
- 同步更新 `docs/reference/llms/config-schema.md` 无需改动（已是目标契约）；如实现细节与之不符，改代码而非改文档。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 4: 控件摘要

**Files:**
- Modify: `src/AtomUI.Tools.LLMsGenerator/Reader/ControlDocModel.cs`（新增 `Summary`）
- Modify: `src/AtomUI.Tools.LLMsGenerator/Reader/ControlDocReader.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Verification/LLMsVerifier.cs`（`ValidateSource`）
- Modify: fixture `overview.md` ×3
- Test: `tests/AtomUI.Tools.LLMsGenerator.Tests/ControlDocReaderTests.cs`、`LLMsVerifierTests.cs`

**Interfaces:**
- Consumes: `LLMsLanguages.Get(control.Language).SummaryKey / SummaryMaxLength`（Task 2）。
- Produces: `ControlDocModel.Summary`（`string`，缺失为空串）。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void ReaderReadsSummaryFromMetadataTable()        // ControlDocReaderTests
{
    var models = FixtureRepository.ReadModels(FixtureRepository.RootPath);
    models.Single(m => m.ControlName == "fake-control").Summary.ShouldBe("触发动作并展示状态的合成控件。");
    FixtureRepository.ReadModels(FixtureRepository.MobileRootPath).Single().Summary
                     .ShouldBe("Synthetic toggle control for English output.");
}

[Fact] public void SourceVerifierRejectsMissingOrInvalidSummary() // LLMsVerifierTests：基于 fixture 模型用 with/重建改 Summary
{
    Diagnose(summary: "").ShouldContain(d => d.Contains("lacks summary (摘要)"));
    Diagnose(summary: new string('字', 81)).ShouldContain(d => d.Contains("summary exceeds 80 characters"));
    Diagnose(summary: "见 [Button](./button.md)").ShouldContain(d => d.Contains("summary must be a single line without links"));
    Diagnose(summary: "第一行\n第二行").ShouldContain(d => d.Contains("summary must be a single line without links"));
}
```

（`ControlDocModel` 是 `init` 属性类；测试辅助可复制 fixture 模型的必要字段构造新实例，沿用 `SourceVerifierReportsIncompleteDocModel` 的写法。）

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~ControlDocReaderTests|FullyQualifiedName~LLMsVerifierTests"`
Expected: 编译失败（`Summary` 未定义）。

- [ ] **Step 3: 实现**

- Reader：`Summary = ReadMetadataValue(metadata, language.SummaryKey, string.Empty)`；摘要行不计入「五项齐全」的显式元数据判定。
- `ValidateSource` 三条诊断：`{control}: overview.md lacks summary ({SummaryKey}).`、`{control}: summary exceeds {max} characters.`（按 `string.Length`）、`{control}: summary must be a single line without links.`（含 `\n` 或 `](`）。
- fixture 元数据表在 `控件状态` 行后追加：fake-control `| 摘要 | 触发动作并展示状态的合成控件。 |`；plain-control `| 摘要 | 没有内部组合层的最简合成控件。 |`；fake-toggle `| Summary | Synthetic toggle control for English output. |`。
- `LLMsControlWriter.StripMetadataTable` 已剥离首个表格，摘要不会重复进入「概述」章节；Step 1 之外补一个断言：`index` 内容不含 `| 摘要 |`。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 5: 版本目录、路径形态与写入边界

**Files:**
- Create: `src/AtomUI.Tools.LLMsGenerator/Catalog/LLMsPaths.cs`
- Create: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsBuildInfo.cs`
- Modify: `Catalog/ControlInventory.cs`（`ControlDocumentInfo.Version`、输出路径）
- Modify: `Reader/ControlDocModel.cs`、`Reader/ControlDocReader.cs`（透传 `Version`）
- Modify: `Writers/GeneratedPathRules.cs`、`Writers/LLMsDocumentationWriter.cs`、`Writers/LLMsRepositoryIndexWriter.cs`（过渡）
- Modify: `Verification/LLMsVerifier.cs`、`Program.cs`
- Modify: `tests/.../FixtureRepository.cs` 及所有断言旧路径的测试
- Test: `ProgramTests.cs`、`LLMsWriterTests.cs`、`LLMsPathsTests.cs`（新）

**Interfaces:**
- Consumes: `ProductVersion`（Task 1）。
- Produces:
  - `public enum LLMsAggregateKind { Full, Small, Semantic }`（`LLMsPaths.cs` 内），manifest 名分别为 `"full"`、`"small"`、`"semantic"`：`static string LLMsPaths.KindName(LLMsAggregateKind kind)`
  - `public static class LLMsPaths`（命名空间 `AtomUI.Tools.LLMsGenerator.Catalog`），返回库内相对路径（`/` 分隔、无 `./`）：
    - `VersionRoot(string product, string version)` → `P/V`
    - `ControlIndex(product, version, control, lang)` → `P/V/controls/<c>/index-<l>.md`；`ControlSemantic(...)` → `.../semantic-<l>.md`
    - `VersionIndex(product, version, lang, defaultLang)` → `P/V/llms.txt` 或 `P/V/llms-<l>.txt`
    - `Aggregate(product, version, LLMsAggregateKind kind, lang)` → `P/V/llms-full-<l>.txt` / `llms-small-<l>.txt` / `llms-semantic-<l>.md`
    - `VersionManifest(product, version)` → `P/V/manifest.json`
    - `ProductEntry(product, lang, defaultLang)` → `P/llms.txt` 或 `P/llms-<l>.txt`；`ProductManifest(product)` → `P/manifest.json`
    - `const string RootIndex = "llms.txt"`、`const string RootManifest = "manifest.json"`
    - `string Relative(string fromDirectory, string path)` → `./` 开头的相对链接（两参数均为库内相对路径）
  - `public sealed record LLMsBuildInfo(ProductVersion Version, string? SourceCommit, string GeneratorVersion)`（命名空间 Writers）
  - `ControlInventory.Discover(string repositoryRoot, LLMsControlSetConfig controlSet, string projectId, string version, string language)`
  - `ControlDocumentInfo.Version`、`ControlDocModel.Version`（`string`）
  - `GeneratedPathRules.IsGeneratedPath(string path, string versionRoot)`：相对 `versionRoot` 为 `llms.txt`、`llms-*.txt`、`llms-*.md`、`manifest.json` 或 `controls/` 前缀
  - `LLMsDocumentationWriter.WriteAll(IReadOnlyList<ControlDocModel> models, LLMsGeneratorConfig config, LLMsBuildInfo build)`
  - `LLMsDocumentationWriter.WriteVersion(string libraryRoot, string versionRoot, IReadOnlyList<GeneratedLLMsFile> files, bool force)`：目录已存在且 `!force` 抛 `InvalidOperationException($"Version {version} already published: {versionRoot}")`；否则清理目录内 stale 后写入
  - `LLMsVerifier.VerifyGeneratedFiles(string libraryRoot, IReadOnlyList<GeneratedLLMsFile> expectedFiles, string versionRoot, IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)`
  - `Program` 内 `internal sealed record LLMsCommandOptions(string Command, string SourceRoot, string LibraryRoot, string ConfigPath, ProductVersion Version, string? SourceCommit, bool Force)` 与 `internal static LLMsCommandOptions ParseOptions(IReadOnlyList<string> args)`
  - `FixtureRepository.Version`（`const string "1.0.0"`）；`DiscoverControls`/`ReadModels` 改用该版本

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void PathsFollowVersionedLayout()                    // LLMsPathsTests
{
    LLMsPaths.ControlIndex("P", "6.1.4", "button", "cn").ShouldBe("P/6.1.4/controls/button/index-cn.md");
    LLMsPaths.VersionIndex("P", "6.1.4", "cn", "cn").ShouldBe("P/6.1.4/llms.txt");
    LLMsPaths.VersionIndex("P", "6.1.4", "en", "cn").ShouldBe("P/6.1.4/llms-en.txt");
    LLMsPaths.Aggregate("P", "6.1.4", LLMsAggregateKind.Small, "cn").ShouldBe("P/6.1.4/llms-small-cn.txt");
    LLMsPaths.ProductEntry("P", "cn", "cn").ShouldBe("P/llms.txt");
    LLMsPaths.Relative("P/6.1.4", "P/6.1.4/controls/button/index-cn.md").ShouldBe("./controls/button/index-cn.md");
    LLMsPaths.Relative("P", "P/6.1.4/llms.txt").ShouldBe("./6.1.4/llms.txt");
}

[Fact] public void GenerateRequiresProductVersion()                 // ProgramTests
{
    Program.Main(["generate", FixtureRepository.RootPath, root]).ShouldBe(1);                          // 缺参数
    Program.Main(["generate", FixtureRepository.RootPath, root, "--product-version", "v1.0.0"]).ShouldBe(1);
    Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0", "--force"]).ShouldBe(1);
}

[Fact] public void GenerateRefusesPublishedVersionWithoutForce()
{
    Generate("1.0.0").ShouldBe(0);
    var index = Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md");
    File.AppendAllText(index, "hand edit\n");
    Generate("1.0.0").ShouldBe(1);                                  // stderr 含 "already published"
    File.ReadAllText(index).ShouldEndWith("hand edit\n");           // 未改动
    Generate("1.0.0", "--force").ShouldBe(0);
    File.ReadAllText(index).ShouldNotContain("hand edit");
}

[Fact] public void PartialVersionDirectoryStillCountsAsPublished()  // Review Focus
{
    Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/controls"));
    Generate("1.0.0").ShouldBe(1);
}

[Fact] public void RegeneratingOneVersionNeverTouchesAnother()      // LLMsWriterTests
{
    Generate("1.0.0"); Generate("1.0.1");
    var before = SnapshotBytes(root, "AtomUI.Tools.Fake/1.0.0");
    Generate("1.0.1", "--force");
    SnapshotBytes(root, "AtomUI.Tools.Fake/1.0.0").ShouldBe(before);
}
```

（`Generate`/`SnapshotBytes` 为测试类私有辅助；`SnapshotBytes` 返回「相对路径 → 字节」有序字典。）
既有测试的路径断言全部插入 `1.0.0/` 段，`Program.Main` 调用全部追加 `--product-version 1.0.0`。

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test`
Expected: 编译失败（`LLMsPaths` 未定义）。

- [ ] **Step 3: 实现**

- `ParseOptions`：位置参数 `<command> <sourceRoot> <libraryRoot>`，选项 `--product-version`（必填，`--product-version is required.`）、`--source-commit`、`--force`（verify 下报 `--force is only valid for generate.`）、`--config`；非法版本由 `ProductVersion.Parse` 的 `FormatException` 经顶层 catch 输出。usage 文案同步新命令行。
- `Program` 构造 `LLMsBuildInfo(version, options.SourceCommit, typeof(Program).Assembly.GetName().Version!.ToString(3))`；generate 调 `WriteVersion(libraryRoot, versionRoot, files, options.Force)`，`InvalidOperationException` 经顶层 catch 输出且退出码 1。
- `LLMsDocumentationWriter.WriteAll` 产出路径全部经 `LLMsPaths`；此任务内索引与聚合内容沿用旧 Writer，仅搬到版本目录（Task 6 重写内容）。
- `ValidateSource` 路径断言改为与 `LLMsPaths.ControlIndex/ControlSemantic` 比较，诊断 `generated output path is not <product>/<version>/controls/<control>/index-<lang>.md.`。
- **过渡**：`LLMsRepositoryIndexWriter.BuildContent` 改为扫描 `<P>/<版本>/llms.txt`，对每个产品用 `VersionSelector.SelectLatest` 选版本并链接 `./<P>/<latest>/llms.txt`；忽略非 SemVer 目录。Task 8 整体替换该类。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 6: 版本索引与聚合（标准 llms.txt）

**Files:**
- Create: `src/AtomUI.Tools.LLMsGenerator/Markdown/GeneratedMarkdown.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsIndexWriter.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsAggregateWriter.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsDocumentationWriter.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Localization/LLMsLanguage.cs`（索引固定文案）
- Test: `LLMsWriterTests.cs`

**Interfaces:**
- Consumes: `LLMsPaths`、`LLMsBuildInfo`（Task 5）；`LLMsLanguage`（Task 2）；`config.Description`、`GetCategoryTitle`（Task 3）；`ControlDocModel.Summary`（Task 4）。
- Produces:
  - `public sealed record GeneratedSection(string Title, string Content)`；`public static class GeneratedMarkdown { static IReadOnlyList<GeneratedSection> SplitH2(string content); static string EscapeLinkText(string text); }`（命名空间 Markdown；`SplitH2` 跳过代码块内的 `## `；`EscapeLinkText` 把 `[`、`]` 转义为 `\[`、`\]`）
  - `LLMsIndexWriter.Write(IReadOnlyList<ControlDocModel> models, LLMsGeneratorConfig config, LLMsBuildInfo build, string language) -> string`
  - `LLMsAggregateWriter.Write(LLMsAggregateKind kind, IReadOnlyList<ControlDocModel> models, IReadOnlyList<GeneratedLLMsFile> controlFiles, LLMsGeneratorConfig config, LLMsBuildInfo build, string language) -> string`
  - `LLMsLanguage` 新增：`DocsSectionTitle`（cn/en 均为 `"Docs"`）、`FullDocsLink`/`FullDocsNote`（cn `全量文档` / `全部控件的完整文档`）、`SmallDocsLink`/`SmallDocsNote`（cn `精简文档` / `每个控件的概述、包与命名空间、何时使用与公共 API`）、`SemanticAggregateLink`/`SemanticAggregateNote`（cn `语义聚合` / `全部控件的语义结构`）、`SemanticDocLinkFormat`（cn `{0} 语义结构`）、`SemanticDocNote`（cn `Semantic Parts、模板部件、伪类与主题边界`）、`OtherLanguagesLabel`（cn `其他语言`）、`LanguageDisplayName`（cn `中文`、en `English`）、`CurrentVersionFormat`（cn ``当前版本：`{0}` ``、en ``Current version: `{0}` ``，Task 8 使用）

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void VersionIndexFollowsLlmsTxtStandard()
{
    var content = WriteFixtureIndex();   // fake-repository, 1.0.0, cn
    content.ShouldStartWith("# AtomUI Tools Fake Controls 1.0.0\n\n> AtomUI Tools 合成测试产品。\n\n生成产物：");
    content.ShouldNotContain("\n### ");
    content.ShouldNotContain("## Source Docs");
    content.ShouldContain("\n## Docs\n\n- [全量文档](./llms-full-cn.txt): 全部控件的完整文档\n- [精简文档](./llms-small-cn.txt): 每个控件的概述、包与命名空间、何时使用与公共 API\n");
    content.ShouldContain("\n## 通用\n\n- [FakeControl](./controls/fake-control/index-cn.md): 触发动作并展示状态的合成控件。\n");
    var optional = content.IndexOf("\n## Optional\n", StringComparison.Ordinal);
    optional.ShouldBeGreaterThan(0);
    content.IndexOf("\n## ", optional + 1, StringComparison.Ordinal).ShouldBe(-1);   // Optional 是最后一个 H2
    content[optional..].ShouldContain("- [FakeControl 语义结构](./controls/fake-control/semantic-cn.md): Semantic Parts、模板部件、伪类与主题边界");
    content[optional..].ShouldContain("- [语义聚合](./llms-semantic-cn.md): 全部控件的语义结构");
    content[optional..].ShouldContain("- [控件文档规范](https://github.com/");
    content.ShouldNotContain("其他语言");                                            // 单语言不输出
}

[Fact] public void LinkTextEscapesBrackets()                                          // Review Focus
{
    GeneratedMarkdown.EscapeLinkText("List[T]").ShouldBe(@"List\[T\]");
}

[Fact] public void SmallAggregateKeepsOnlyCoreSections()
{
    var small = FileContent(LLMsAggregateKind.Small);
    small.ShouldContain("Source: ./controls/fake-control/index-cn.md");
    small.ShouldContain("## 公共 API");
    small.ShouldNotContain("## 源码索引");
    small.ShouldNotContain("## 使用示例");
    small.ShouldContain("> 触发动作并展示状态的合成控件。");
}

[Fact] public void SplitH2IgnoresHeadingsInsideCodeBlocks()
{
    GeneratedMarkdown.SplitH2("# T\n\n## A\n\n```md\n## not\n```\n\n## B\n\nb\n")
                     .Select(s => s.Title).ShouldBe(["A", "B"]);
}
```

更新 `RootAndAggregateWritersCoverEveryFixtureControl`、`EnglishProjectWritersUseConfiguredLanguageSuffixes` 到新结构（en 产品：H1 `AtomUI Tools Fake Mobile 1.0.0`、分类 `## General`、标记 `Generated file:`）。

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~LLMsWriterTests"`
Expected: FAIL（旧索引含 `###` 与 `## Source Docs`）。

- [ ] **Step 3: 实现**

- 版本索引结构严格按 `repository-layout.md`「版本索引」：H1、blockquote、生成标记段落（无 `> `）、（多语言时）其他语言段落、`## Docs`、按 `config` 分类顺序的分类 H2（标题 `GetCategoryTitle`，空分类不输出）、`## Optional`（各控件语义文档 → 语义聚合 → `relatedDocs`，外链无说明）。链接文本经 `EscapeLinkText`。
- 聚合头部：`# {displayName} {version}`、空行、`> {description}`、空行、`> {marker}`；每个控件片段前 `Source: ./controls/<c>/<file>`。small 片段 = 控件 H1、空行、`> {summary}`、空行，再接 `SplitH2` 中 ID 为 `overview`、`package`、`usage`、`api` 的四节（ID 经 `LLMsLanguages.SectionIdForTitle` 识别）。
- `WriteAll` 产出顺序：控件文档 → 版本索引 → full → small → semantic（Task 7 在末尾追加 manifest）。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 7: 版本级 manifest 与源提交读取

**Files:**
- Create: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsHash.cs`
- Create: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsManifestWriter.cs`
- Create: `src/AtomUI.Tools.LLMsGenerator/Catalog/GitHeadReader.cs`
- Modify: `Writers/LLMsDocumentationWriter.cs`（追加 manifest）、`Program.cs`（sourceCommit 回退）
- Test: `LLMsManifestTests.cs`（新）、`GitHeadReaderTests.cs`（新）

**Interfaces:**
- Consumes: `LLMsPaths`、`LLMsBuildInfo`（Task 5）；`GeneratedMarkdown.SplitH2`、`LLMsLanguages.SectionIdForTitle`（Task 6/2）。
- Produces:
  - `public static class LLMsHash { static string Sha256(string content); static int ByteCount(string content); }`（均基于 LF 归一后的 UTF-8 字节）
  - `public static class LLMsManifestWriter { const int SchemaVersion = 1; static string WriteVersionManifest(IReadOnlyList<ControlDocModel> models, IReadOnlyList<GeneratedLLMsFile> versionFiles, LLMsGeneratorConfig config, LLMsBuildInfo build); static JsonWriterOptions WriterOptions { get; } }`
  - `public static class GitHeadReader { static string? TryRead(string sourceRoot); }`：只读文件解析，不启动 git 进程

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void VersionManifestDescribesEveryGeneratedFile()
{
    var (files, manifestText) = GenerateInMemory("1.0.0", sourceCommit: "a1b2c3d");
    using var doc = JsonDocument.Parse(manifestText);
    var root = doc.RootElement;
    root.GetProperty("schemaVersion").GetInt32().ShouldBe(1);
    root.GetProperty("product").GetString().ShouldBe("AtomUI.Tools.Fake");
    root.GetProperty("version").GetString().ShouldBe("1.0.0");
    root.GetProperty("sourceCommit").GetString().ShouldBe("a1b2c3d");
    root.GetProperty("languages").EnumerateArray().Select(e => e.GetString()).ShouldBe(["cn"]);
    root.EnumerateObject().Select(p => p.Name).ShouldBe(["schemaVersion", "product", "displayName", "version", "sourceCommit",
        "generator", "description", "defaultLanguage", "languages", "indexes", "aggregates", "categories", "controls"]);
    var control = root.GetProperty("controls")[0];
    control.GetProperty("id").GetString().ShouldBe("fake-control");
    var index = control.GetProperty("docs").GetProperty("cn").GetProperty("index");
    var indexFile = files.Single(f => f.Path == "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md");
    index.GetProperty("path").GetString().ShouldBe("controls/fake-control/index-cn.md");
    index.GetProperty("sha256").GetString().ShouldBe(LLMsHash.Sha256(indexFile.Content));
    index.GetProperty("sections").EnumerateArray().Select(s => s.GetProperty("id").GetString()).ShouldBe(LLMsSectionIds.IndexOrder);
    control.GetProperty("docs").GetProperty("cn").GetProperty("summary").GetString().ShouldBe("触发动作并展示状态的合成控件。");
}

[Fact] public void ManifestOmitsUnknownSourceCommitAndHasNoTimestamp()
{
    var (_, text) = GenerateInMemory("1.0.0", sourceCommit: null);
    text.ShouldNotContain("sourceCommit");
    text.ShouldNotContain("generatedAt");
    text.ShouldContain("触发动作");          // 中文不转义
    text.ShouldNotContain("\r");
    text.ShouldEndWith("}\n");
}

[Fact] public void HashIgnoresLineEndings() => LLMsHash.Sha256("a\r\nb\n").ShouldBe(LLMsHash.Sha256("a\nb\n"));

// GitHeadReaderTests：在临时目录手工构造 .git
[Fact] public void ReadsDetachedHead()            // .git/HEAD = 40 位十六进制 → 原样返回
[Fact] public void ReadsBranchRef()               // HEAD = "ref: refs/heads/main"，refs/heads/main 存在
[Fact] public void ReadsPackedRef()               // refs 文件不存在，packed-refs 含 "<sha> refs/heads/main"
[Fact] public void FollowsWorktreeGitFile()       // .git 为文件 "gitdir: <abs path>"
[Fact] public void ReturnsNullWhenUnavailable()   // 无 .git、HEAD 内容非法 → null
```

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~LLMsManifestTests|FullyQualifiedName~GitHeadReaderTests"`
Expected: 编译失败。

- [ ] **Step 3: 实现**

- `WriteVersionManifest` 用 `Utf8JsonWriter` 按 `manifest-schema.md`「版本级」示例的属性顺序逐个写出；`indexes`/`aggregates`/`docs.<lang>.*` 的 `path` 为相对版本目录；`sections` 由 `SplitH2` 得出，`id` 经 `SectionIdForTitle`（未知标题是生成器缺陷：抛 `InvalidOperationException`）；`categories` 只含实际出现的分类；可选值未知时省略属性。
- `WriteAll` 末尾追加 `LLMsPaths.VersionManifest` 文件（它的哈希依赖前面已生成的文件，必须最后生成）。
- `Program`：`options.SourceCommit ?? GitHeadReader.TryRead(options.SourceRoot)`。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 8: 产品入口、库根索引与上两级 manifest

**Files:**
- Create: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsLibraryIndexWriter.cs`
- Delete: `src/AtomUI.Tools.LLMsGenerator/Writers/LLMsRepositoryIndexWriter.cs`
- Modify: `Program.cs`、`Verification/LLMsVerifier.cs`（`VerifyRepositoryIndex` → `VerifyLibraryIndexes`）
- Test: `LLMsLibraryIndexTests.cs`（新）；Modify `ProgramTests.cs`、`LLMsWriterTests.cs`、`LLMsVerifierTests.cs`

**Interfaces:**
- Consumes: `VersionSelector`（Task 1）、`LLMsPaths`（Task 5）、`LLMsLanguage.CurrentVersionFormat`（Task 6）、版本级 manifest 格式（Task 7）。
- Produces:
  - `public static class LLMsLibraryIndexWriter`
    - `static IReadOnlyList<GeneratedLLMsFile> BuildProductFiles(string libraryRoot, string productId)`：产品入口（每种语言一份）+ 产品级 manifest；只读磁盘上的 `<P>/<SemVer>/manifest.json` 与对应版本索引
    - `static IReadOnlyList<GeneratedLLMsFile> BuildRootFiles(string libraryRoot)`：库根 `llms.txt` + 库级 manifest；只读磁盘上的各产品级 manifest 及其 latest 版本级 manifest
    - `static void Write(string libraryRoot, IReadOnlyList<GeneratedLLMsFile> files)`
  - `LLMsVerifier.VerifyLibraryIndexes(string libraryRoot, string productId) -> IReadOnlyList<string>`：重建结果与磁盘逐字节比较，缺失 `... is missing.`、不一致 `... is stale.`

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void ProductEntryPointsAtLatestWithHistory()
{
    Generate("1.0.0"); Generate("1.0.1"); Generate("1.1.0-beta.1"); Generate("0.9.0");
    var entry = Read("AtomUI.Tools.Fake/llms.txt");
    entry.ShouldStartWith("# AtomUI Tools Fake Controls\n\n> AtomUI Tools 合成测试产品。\n");
    entry.ShouldContain("当前版本：`1.0.1`");
    entry.ShouldContain("- [FakeControl](./1.0.1/controls/fake-control/index-cn.md): 触发动作并展示状态的合成控件。");
    entry.ShouldContain("- [全量文档](./1.0.1/llms-full-cn.txt)");
    var optional = entry[entry.IndexOf("\n## Optional\n", StringComparison.Ordinal)..];
    optional.ShouldEndWith("- [AtomUI Tools Fake Controls 1.1.0-beta.1](./1.1.0-beta.1/llms.txt)\n- [AtomUI Tools Fake Controls 0.9.0](./0.9.0/llms.txt)\n");
    optional.ShouldNotContain("](./1.0.0/llms.txt)");                       // 同系列只列最高
}

[Fact] public void ProductManifestListsVersionsDescending()
{
    // 同上四个版本 → latest "1.0.1"；versions 顺序 1.1.0-beta.1, 1.0.1, 1.0.0, 0.9.0；beta 的 prerelease = true
}

[Fact] public void RootIndexListsEveryProductIncrementally()
{
    Generate(FixtureRepository.RootPath, "1.0.0");
    Generate(FixtureRepository.MobileRootPath, "2.0.0");
    Generate(FixtureRepository.RootPath, "1.0.1");
    var root = Read("llms.txt");
    root.ShouldStartWith("# AtomUI LLMS\n\n> AtomUI 生态各产品面向 LLM 的文档索引。\n");
    root.ShouldContain("- [AtomUI Tools Fake Controls](./AtomUI.Tools.Fake/llms.txt): AtomUI Tools 合成测试产品。\n- [AtomUI Tools Fake Mobile](./AtomUI.Tools.FakeMobile/llms.txt): AtomUI Tools synthetic mobile product.");
    // manifest.json：products[0].latest == "1.0.1"，products[1].latest == "2.0.0"，manifest 路径 "AtomUI.Tools.Fake/manifest.json"
}

[Fact] public void LibraryRebuildIgnoresNonProductEntries()                  // Review Focus
{
    File.WriteAllText(Path.Combine(root, "README.md"), "keep\n");
    Directory.CreateDirectory(Path.Combine(root, ".github/workflows"));
    Directory.CreateDirectory(Path.Combine(root, "Scratch"));                   // 无 manifest
    Generate("1.0.0");
    File.ReadAllText(Path.Combine(root, "README.md")).ShouldBe("keep\n");
    Read("llms.txt").ShouldNotContain("Scratch");
    Read("llms.txt").ShouldNotContain(".github");
}

[Fact] public void ProductRebuildIgnoresNonVersionDirectories()              // Review Focus
{
    Generate("1.0.0");
    Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/draft"));
    Directory.CreateDirectory(Path.Combine(root, "AtomUI.Tools.Fake/6.1"));
    Generate("1.0.1").ShouldBe(0);
    Read("AtomUI.Tools.Fake/manifest.json").ShouldNotContain("draft");
}

[Fact] public void VerifyDetectsStaleProductEntry()
{
    Generate("1.0.0");
    File.AppendAllText(Path.Combine(root, "AtomUI.Tools.Fake/llms.txt"), "x\n");
    LLMsVerifier.VerifyLibraryIndexes(root, "AtomUI.Tools.Fake").ShouldContain(d => d.Contains("AtomUI.Tools.Fake/llms.txt") && d.Contains("is stale"));
}
```

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~LLMsLibraryIndexTests"`
Expected: 编译失败（`LLMsLibraryIndexWriter` 未定义）。

- [ ] **Step 3: 实现**

- `BuildProductFiles`：枚举 `<P>/*`，仅保留名称可 `ProductVersion.TryParse` 且含 `manifest.json` 的目录；`SelectLatest`；读取 latest 版本级 manifest 取 `displayName`、`defaultLanguage`、`languages`。产品入口由 latest 版本索引文本派生（`repository-layout.md`「产品入口」）：H1 去掉 ` <version>`；在生成标记段落后插入 `CurrentVersionFormat` 段落；所有 `](./` 改写为 `](./<latest>/`，但「其他语言」段落中指向 `llms-<lang>.txt` 的链接改写为同级入口（P1 单语言不出现）；`## Optional` 末尾追加 `SelectHistory` 每项 `- [<displayName> <v>](./<v>/llms.txt)`。产品级 manifest 按 `manifest-schema.md`「产品级」。
- `BuildRootFiles`：枚举库根下含产品级 manifest 的目录（按名称序数），读 latest 版本级 manifest；库根 `llms.txt` 按 `repository-layout.md`「库根索引」，统一 cn 标记段落；库级 manifest 按「库级」。
- `Program` generate：`WriteVersion` → `Write(BuildProductFiles)` → `Write(BuildRootFiles)` → 校验；verify：`VerifyGeneratedFiles` + `VerifyLibraryIndexes`。成功消息改为 `Generated {n} controls and {m} LLMS files for {product} {version}.` / `Verified ...`。
- 删除 Task 5 的过渡实现及 `RepositoryIndexAggregatesProjectsAndSurvivesIncrementalGeneration`（由 `RootIndexListsEveryProductIncrementally` 取代）。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 9: 结构、链接与 manifest 完整性校验

**Files:**
- Create: `src/AtomUI.Tools.LLMsGenerator/Verification/LLMsTxtStructure.cs`
- Modify: `src/AtomUI.Tools.LLMsGenerator/Verification/LLMsVerifier.cs`、`Program.cs`
- Test: `LLMsVerifierTests.cs`

**Interfaces:**
- Consumes: `GeneratedMarkdown`（Task 6）、`LLMsPaths`（Task 5）、`LLMsHash`（Task 7）、`LLMsLibraryIndexWriter` 产出的文件集（Task 8）。
- Produces:
  - `public static partial class LLMsTxtStructure { static IReadOnlyList<string> Validate(string path, string content); }`：诊断前缀 `{path}: llms.txt structure: `，规则：首行为唯一 H1；H1 后首个非空块为 blockquote；不存在 H3 及更深标题；每个 H2 节内非空行全部匹配参考链接正则 `^-\s*\[(?<title>[^\]]+)\]\((?<url>[^\)]+)\)(?::\s*(?<desc>.*))?$`（转义的 `\[`、`\]` 视为普通字符）；`## Optional` 若存在必须是最后一个 H2
  - `LLMsVerifier.VerifyLinks(string libraryRoot, IReadOnlyList<GeneratedLLMsFile> files) -> IReadOnlyList<string>`：对所有 `llms*.txt` 中非 `http(s)://` 链接，目标（相对文件所在目录解析）必须存在于 `files` 或磁盘，否则 `{path}: broken link {url}.`；版本目录内的文件链接不得解析到版本目录之外，否则 `{path}: link leaves version directory {url}.`
  - `LLMsVerifier.VerifyManifestIntegrity(string libraryRoot, string productId) -> IReadOnlyList<string>`：对该产品每个版本级 manifest 列出的文件检查存在、`bytes`、`sha256`，不一致 `{path}: manifest mismatch ({field}).`

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void StructureRejectsNonStandardIndexes()
{
    LLMsTxtStructure.Validate("x", "# T\n\n> s\n\n## A\n\n### B\n").ShouldContain(d => d.Contains("H3"));
    LLMsTxtStructure.Validate("x", "intro\n# T\n").ShouldContain(d => d.Contains("first line"));
    LLMsTxtStructure.Validate("x", "# T\n\nno quote\n").ShouldContain(d => d.Contains("blockquote"));
    LLMsTxtStructure.Validate("x", "# T\n\n> s\n\n## A\n\nplain text\n").ShouldContain(d => d.Contains("link list"));
    LLMsTxtStructure.Validate("x", "# T\n\n> s\n\n## Optional\n\n- [a](./a)\n\n## B\n\n- [b](./b)\n").ShouldContain(d => d.Contains("Optional"));
    LLMsTxtStructure.Validate("x", "# T\n\n> s\n\np\n\n## A\n\n- [List\\[T\\]](./a): n\n").ShouldBeEmpty();
}

[Fact] public void EveryGeneratedLlmsTxtPassesStructureAndLinkChecks()
{
    GenerateTwoVersionsAndTwoProducts();
    foreach (var path in Directory.GetFiles(root, "llms*.txt", SearchOption.AllDirectories).Where(p => !p.Contains("llms-full-") && !p.Contains("llms-small-")))
        LLMsTxtStructure.Validate(path, File.ReadAllText(path)).ShouldBeEmpty();
    LLMsVerifier.VerifyLinks(root, []).ShouldBeEmpty();
}

[Fact] public void LinkCheckReportsMissingTarget()
{
    Generate("1.0.0");
    File.Delete(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/semantic-cn.md"));
    LLMsVerifier.VerifyLinks(root, []).ShouldContain(d => d.Contains("broken link ./controls/fake-control/semantic-cn.md"));
}

[Fact] public void ManifestIntegrityReportsTampering()
{
    Generate("1.0.0");
    File.AppendAllText(Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/llms-small-cn.txt"), "x\n");
    LLMsVerifier.VerifyManifestIntegrity(root, "AtomUI.Tools.Fake").ShouldContain(d => d.Contains("manifest mismatch (sha256)"));
}

[Fact] public void ManifestIntegrityIgnoresLineEndings()                       // Review Focus
{
    Generate("1.0.0");
    var path = Path.Combine(root, "AtomUI.Tools.Fake/1.0.0/controls/fake-control/index-cn.md");
    File.WriteAllText(path, File.ReadAllText(path).ReplaceLineEndings("\r\n"));
    LLMsVerifier.VerifyManifestIntegrity(root, "AtomUI.Tools.Fake").ShouldBeEmpty();
    Program.Main(["verify", FixtureRepository.RootPath, root, "--product-version", "1.0.0"]).ShouldBe(0);
}
```

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet test --filter "FullyQualifiedName~LLMsVerifierTests"`
Expected: 编译失败（`LLMsTxtStructure` 未定义）。

- [ ] **Step 3: 实现**

- `ValidateGeneratedContent` 对路径文件名匹配 `llms.txt` 或 `llms-<lang>.txt`（不含 `full`/`small`）的文件追加 `LLMsTxtStructure.Validate`。
- `Program` generate 写入后、verify 比对后都追加 `VerifyLinks(libraryRoot, [])` 与 `VerifyManifestIntegrity(libraryRoot, productId)`；任一诊断即退出码 1。

- [ ] **Step 4: 跑全量测试确认绿**

Run: `dotnet test`
Expected: 全部 PASS。

---

### Task 10: 端到端锁定、文档同步与收尾验证

**Files:**
- Modify: `tests/AtomUI.Tools.LLMsGenerator.Tests/ProgramTests.cs`
- Modify: `README.nuget.md`、`src/AtomUI.Tools.LLMsGenerator/AtomUI.Tools.LLMsGenerator.csproj`（`Description` 文案）
- Modify（仅当实现与正式文档不一致时）: `docs/reference/llms/*.md`、`docs/tools/llms-generator/overview.md`
- Modify: `docs/superpowers/specs/2026-10-30-llms-standard-library-design.md`（状态改为「P1 已实施」）

**Interfaces:**
- Consumes: 全部前序任务。
- Produces: 无新接口。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void GenerationIsDeterministic()
{
    var a = CreateTempTargetRoot(); var b = CreateTempTargetRoot();
    foreach (var r in new[] { a, b })
    {
        Main(["generate", FixtureRepository.RootPath, r, "--product-version", "1.0.0", "--source-commit", "abc"]).ShouldBe(0);
        Main(["generate", FixtureRepository.MobileRootPath, r, "--product-version", "2.0.0", "--source-commit", "abc"]).ShouldBe(0);
    }
    SnapshotBytes(a, "").ShouldBe(SnapshotBytes(b, ""));
}

[Fact] public void VerifyPassesAfterOtherProductsPublish()
{
    // 生成 Fake 1.0.0 → 生成 FakeMobile 2.0.0 → verify Fake 1.0.0 返回 0（库根已含两产品，按扫描重建比对）
}
```

把 `GenerateSupportsTwoProjectsSharingOneTargetRepository`、`VerifyDetectsTamperedGeneratedFile` 迁移到版本化路径并保留。

- [ ] **Step 2: 跑测试确认失败或通过**

Run: `dotnet test --filter "FullyQualifiedName~ProgramTests"`
Expected: 若前序任务正确，这两个用例直接 PASS（属于锁定测试）；若 FAIL，按 superpowers:systematic-debugging 定位所属任务修复。

- [ ] **Step 3: 文档同步**

- `README.nuget.md`：命令行改为 `atomui-llms-gen generate <sourceRoot> <libraryRoot> --product-version <semver> [--source-commit <sha>] [--force] [--config <path>]`，补一段产物结构简介（链接 `docs/reference/llms/repository-layout.md` 的 GitHub 地址）。
- csproj `Description`：`... writes llms.txt indexes, per-control Markdown and manifest.json into a shared, versioned LLMS library.`
- 逐条核对正式文档中的诊断特征、命令参数、产物格式与实现一致；不一致时以正式文档为契约修代码，确属文档错误才改文档并在 spec 记录。

- [ ] **Step 4: 全量测试与 fixture 端到端**

```bash
dotnet test
LIB=$(mktemp -d)
P=src/AtomUI.Tools.LLMsGenerator/AtomUI.Tools.LLMsGenerator.csproj
F=tests/AtomUI.Tools.LLMsGenerator.Tests/fixtures
dotnet run --project $P -- generate $F/fake-repository "$LIB" --product-version 1.0.0
dotnet run --project $P -- generate $F/fake-repository "$LIB" --product-version 1.0.1
dotnet run --project $P -- generate $F/fake-mobile-repository "$LIB" --product-version 2.0.0
dotnet run --project $P -- generate $F/fake-repository "$LIB" --product-version 1.0.1; echo "republish exit=$?"
dotnet run --project $P -- verify $F/fake-repository "$LIB" --product-version 1.0.1; echo "verify exit=$?"
echo "hand edit" >> "$LIB/AtomUI.Tools.Fake/1.0.1/controls/fake-control/index-cn.md"
dotnet run --project $P -- verify $F/fake-repository "$LIB" --product-version 1.0.1; echo "tampered exit=$?"
find "$LIB" -type f | sort
```

Expected: 全部测试 PASS；三次首发 generate 退出 0；`republish exit=1`（`already published`）；`verify exit=0`；`tampered exit=1` 且诊断含 `generated file is stale` 与 `manifest mismatch`；文件树与 `repository-layout.md` 目录结构一致。

- [ ] **Step 5: 外部解析抽查（需用户同意安装 `llms-txt`）**

征得用户同意后：`python3 -m venv <scratch>/venv && <scratch>/venv/bin/pip install llms-txt`，对 `$LIB/llms.txt`、`$LIB/AtomUI.Tools.Fake/llms.txt`、`$LIB/AtomUI.Tools.Fake/1.0.1/llms.txt` 执行 `llms_txt2ctx <file>`。
Expected: 无异常；输出的 XML 中各 H2 节名为 `Docs`、`通用`、`Optional`（不出现 `# ` 前缀的伪节）。未获同意则跳过并在交付说明中注明。

- [ ] **Step 6: 交付审查**

汇总改动清单、测试数量与端到端输出交用户审查；**不执行任何 git 提交**，等待用户明确指令。
