# M1 知识模型对齐实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `AtomUI.Tools.Agent.Knowledge` 的模型与读写器逐字符合知识清单 schema、产品知识包 schema 与 `token-values.json` 格式，供 M2–M6 与 AtomUI.Cli 使用。

**Architecture:** 一套共享模型同时服务两种产物：知识清单（缩进 JSON，只写清单字段）与产品知识包（紧凑 JSON，额外写
「仅知识包」字段）。条目与成员类型上新增的仅知识包属性（所属程序集、本地化说明、`since`、Token 取值、叙述）由知识清单写出器
忽略、由知识包写出器写出，避免两套平行模型。JSON 写出继续不依赖任何 JSON 库（Knowledge 包保持零依赖，便于 AtomUI.Cli 以 AOT 引用）；读取器只在 net10.0。

**Tech Stack:** C#（netstandard2.0；net10.0）、`System.Text.Json`（仅读取器）、xUnit v3 + Shouldly。
测试命令：`dotnet test tests/AtomUI.Tools.Agent.Knowledge.Tests/AtomUI.Tools.Agent.Knowledge.Tests.csproj --framework net10.0`。

**Spec:** `docs/reference/agent-docs/knowledge-schema.md`、`docs/reference/agent-docs/bundle-schema.md`、
`docs/reference/agent-docs/theme-contract.md`（Token 快照入口与校验）、`docs/reference/agent-docs/conformance.md`（标准版本 1）；
路线图 `docs/developments/plans/2026-12-04-agent-docs-roadmap.md`（M1）。

## Global Constraints

- 执行期间不做任何写 git 的操作；全部任务完成后交用户审查。每个任务以「构建 0 警告 + Knowledge 与 SourceGeneration 测试全绿」收尾。
- 包未发布，不保留兼容：删除的字段与类型直接删除。
- 知识清单：UTF-8 无 BOM、LF、两空格缩进、以换行结尾；值未知省略不写 `null`；数组展开多行，空数组写 `[]`（例外：`extensionDescriptors`、
  `extensions`、模板节点 `children` 为空时省略；`truncated` 只在为 `true` 时写出）。
- 知识包：紧凑 JSON（无无意义空白），以单个 `\n` 结尾；值未知或空数组一律省略；条目数组按 `id` 序数排序，成员数组保持原顺序。
- 本地化文本：对象，键的顺序即插入顺序（由生产方保证「默认语言在前」）；成员说明总带 `en`。
- 读取器：不认识的 `schemaVersion` 抛 `InvalidOperationException`，消息分别为 `Unsupported agent knowledge schemaVersion '{n}'.` 与
  `Unsupported agent bundle schemaVersion '{n}'.`；`token-values.json` 读取不拒绝版本，由校验器报告。
- 新增公共类型都在命名空间 `AtomUI.Tools.Agent.Knowledge`，模型类放 `Model/`，读写器放 `Json/`。
- 不引入新依赖。

## Review Focus

- 同一个知识模型对象先写知识清单、再写知识包：清单中绝不出现 `assembly`（条目级）、`since`（属性与 Semantic Part 之外）、对象形式的
  `summary`、`values`、`narrative` → Task 2 测试 `KnowledgeWriterOmitsBundleOnlyFields`。
- 本地化文本键顺序：先 `Set("cn")` 再 `Set("en")`，再次 `Set("cn")` 替换文本时位置不变 → Task 2 测试 `LocalizedTextKeepsFirstInsertionOrder`。
- 扩展字段值为数字或布尔时写成 JSON 数字/布尔而非字符串，且数字使用不变文化（`1.5` 不写成 `1,5`）→ Task 3 测试 `ExtensionValuesUseJsonTypesAndInvariantCulture`（在 `de-DE` 文化下运行）。
- `token-values.json` 中某 Token 的取值引用了未声明的取值组合：校验器报告而不是读取时崩溃 → Task 4 测试 `ValidatorReportsUndeclaredVariant`。
- 知识包读取遇到未知属性：忽略并成功读取（同版本内只允许新增可选属性）→ Task 5 测试 `ReaderIgnoresUnknownProperties`。

---

### Task 1: 共享 JSON 写出器（缩进与紧凑）

**Files:**
- Create: `src/AtomUI.Tools.Agent.Knowledge/Json/JsonOut.cs`（从 `KnowledgeJsonWriter` 的私有嵌套类移出，改为 `internal sealed`）
- Move: `src/AtomUI.Tools.Agent.Knowledge/KnowledgeJsonWriter.cs` → `Json/KnowledgeJsonWriter.cs`；`KnowledgeJsonReader.cs` → `Json/KnowledgeJsonReader.cs`
- Modify: `src/AtomUI.Tools.Agent.Knowledge/AtomUI.Tools.Agent.Knowledge.csproj`（`<InternalsVisibleTo Include="AtomUI.Tools.Agent.Knowledge.Tests" />`）
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/JsonOutTests.cs`

**Interfaces:**
- Produces: `internal sealed class JsonOut`，构造 `JsonOut(bool indented)`；保留现有方法（`BeginObject`、`EndObject`、`BeginArray`、`EndArray`、`Name`、`Str`、
  `OptStr`、`Bool`、`Int`、`Long`、`Strings`、`Objects<T>`、`Raw`、`ToString`），新增：
  - `void OptBool(string name, bool value)`：只在 `true` 时写出；
  - `void Number(string name, string invariantNumber)`：原样写出数字文本；
  - `void OptStrings(string name, List<string> values)`、`void OptObjects<T>(string name, List<T> items, Action<JsonOut, T> write)`：空时省略。
  - 本地化文本的写出方法 `Text` 在 Task 2 随 `LocalizedText` 一起加入。

- [x] **Step 1: 写失败测试**

```csharp
[Fact] public void CompactModeHasNoInsignificantWhitespace()
{
    var o = new JsonOut(indented: false);
    o.BeginObject(); o.Str("a", "x"); o.Strings("b", ["1", "2"]); o.EndObject();
    o.ToString().ShouldBe("{\"a\":\"x\",\"b\":[\"1\",\"2\"]}");
}
[Fact] public void OptionalWritersOmitEmptyValues()
{
    var o = new JsonOut(indented: false);
    o.BeginObject(); o.OptBool("t", false); o.OptStrings("s", []); o.OptObjects<int>("o", [], (_, _) => { }); o.Str("k", "v"); o.EndObject();
    o.ToString().ShouldBe("{\"k\":\"v\"}");
}
```

- [x] **Step 2: 运行确认失败**（`JsonOut` 不可访问）。
- [x] **Step 3: 移出 `JsonOut`，加入 `indented` 参数与新方法；`KnowledgeJsonWriter` 改用 `new JsonOut(indented: true)`。**
- [x] **Step 4: 运行 Knowledge 全部测试**，Expected：新测试通过，`KnowledgeJsonTests` 输出逐字节不变。

### Task 2: 知识清单模型对齐与仅知识包字段

**Files:**
- Create: `Model/LocalizedText.cs`、`Model/AbstractTemplateKnowledge.cs`、`Model/TemplateNodeKnowledge.cs`、`Model/TokenVariantValueKnowledge.cs`、
  `Model/ComponentNarrativeKnowledge.cs`、`Model/AlternativeKnowledge.cs`
- Delete: `Model/TokenValueKnowledge.cs`
- Modify: `Model/KnowledgeDocument.cs`、`ComponentKnowledge.cs`、`ControlTokensKnowledge.cs`、`TokenKnowledge.cs`、`GlobalTokenKnowledge.cs`、
  `PropertyKnowledge.cs`、`EventKnowledge.cs`、`MethodKnowledge.cs`、`DataTypeKnowledge.cs`、`EnumKnowledge.cs`、`EnumMemberKnowledge.cs`、
  `PseudoClassKnowledge.cs`、`SemanticPartKnowledge.cs`；`Json/KnowledgeJsonWriter.cs`、`Json/KnowledgeJsonReader.cs`
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/KnowledgeJsonTests.cs`、`LocalizedTextTests.cs`

**Interfaces:**
- Produces：
  - `public sealed class LocalizedText : IEnumerable<KeyValuePair<string, string>>`：`int Count`、`void Set(string language, string text)`（已存在的键原位替换）、
    `bool TryGet(string language, out string text)`、`static LocalizedText Of(string language, string text)`。
  - `JsonOut.Text(string name, LocalizedText? text)`：`null` 或空时省略，否则按插入顺序写对象。
  - `KnowledgeDocument`：新增 `int Standard = 1`；删除 `TokenAlgorithms`。
  - `ControlTokensKnowledge`：新增 `string Id`（Token 集文档注释 ID，写在 `identity` 之前）。
  - `TokenKnowledge`：`Name`、`Type`、`Summary`；删除 `Expression`、`Values`。`GlobalTokenKnowledge`：`Name`、`Layer`、`Type`、`Summary`；删除 `Expression`、`Values`。
  - `AbstractTemplateKnowledge { string Theme; TemplateNodeKnowledge Root }`；`TemplateNodeKnowledge { string Type; string? Name; string? Stability; bool Truncated; List<TemplateNodeKnowledge> Children }`；
    `ComponentKnowledge.AbstractTemplate`（写在 `templateParts` 之后、`controlTokens` 之前）。
  - 仅知识包属性（知识清单写出器忽略）：
    - 所有条目与成员类型（组件、属性、事件、方法、数据类型、枚举、枚举成员、伪类、Semantic Part、Token、全局 Token）：`LocalizedText? LocalizedSummary`；
    - 组件、事件、方法、数据类型、枚举、枚举成员、Token、全局 Token：`string? Since`（属性与 Semantic Part 已有 `Since`，继续写入知识清单）；
    - 组件、数据类型、枚举、全局 Token：`string? Assembly`；
    - Token 与全局 Token：`List<TokenVariantValueKnowledge> Values`，`TokenVariantValueKnowledge { string Variant; string Value }`；
    - 组件：`ComponentNarrativeKnowledge? Narrative`、`string? NarrativeOf`；
      `ComponentNarrativeKnowledge { string Source; LocalizedText? Usage, NotUsage, Composition, Pitfalls; List<AlternativeKnowledge> Alternatives; List<string> Examples, Rules, References }`；
      `AlternativeKnowledge { string Component; LocalizedText When }`。

- [x] **Step 1: 更新与新增失败测试**

```csharp
[Fact] public void WritesPropertiesInSchemaOrderAndOmitsNulls()   // 修改
    => TopLevelNames(KnowledgeJsonWriter.Write(SampleDocument())).ShouldBe(
        ["schemaVersion", "standard", "assembly", "extractor", "dependencies", "xmlns", "components", "dataTypes", "enums", "globalTokens"]);

[Fact] public void AbstractTemplateRoundTripsAndOmitsEmptyChildren()
// 根节点 Border（一个子节点 ContentPresenter，Name=PART_ContentPresenter，Stability=internal-observable），
// 断言 JSON 含 "\"theme\": \"ButtonTheme\""、子节点无 "children"、无 "truncated"；Read(Write(doc)) 再 Write 逐字节相同。

[Fact] public void ControlTokenSetIdIsWrittenBeforeIdentity()

[Fact] public void KnowledgeWriterOmitsBundleOnlyFields()
// 给组件设置 Assembly、LocalizedSummary、Since、Narrative，给 Token 设置 Values；
// 断言 JSON 不含 "\"assembly\": \"", "narrative", "\"values\"", "\"since\""（组件级）。

[Fact] public void LocalizedTextKeepsFirstInsertionOrder()   // LocalizedTextTests
// Set("cn","a"); Set("en","b"); Set("cn","c") → 枚举顺序 [("cn","c"),("en","b")]
```

- [x] **Step 2: 运行确认失败。**
- [x] **Step 3: 实现模型变更与写出器/读取器**：清单写出器写 `standard`、`controlTokens.id`、`abstractTemplate`，不写任何仅知识包属性；读取器恢复清单字段。
- [x] **Step 4: 修正 SourceGeneration 中对已删除成员的引用（预期无）并运行两套测试**

Run: `dotnet test tests/AtomUI.Tools.Agent.Knowledge.Tests/AtomUI.Tools.Agent.Knowledge.Tests.csproj --framework net10.0 && dotnet test tests/AtomUI.Tools.Agent.SourceGeneration.Tests/AtomUI.Tools.Agent.SourceGeneration.Tests.csproj --framework net10.0`
Expected: 全绿。生成器输出的清单因新增 `standard` 而变化的快照断言同步更新。

### Task 3: 知识清单扩展

**Files:**
- Create: `Model/ExtensionDescriptorKnowledge.cs`、`Model/ExtensionFieldDescriptorKnowledge.cs`、`Model/ExtensionEntryKnowledge.cs`、`Model/ExtensionFieldValueKnowledge.cs`
- Modify: `Model/KnowledgeDocument.cs`、`Model/ComponentKnowledge.cs`、`Json/KnowledgeJsonWriter.cs`、`Json/KnowledgeJsonReader.cs`
- Create: `Json/ExtensionJson.cs`（扩展的写出与读取，供清单与知识包共用）
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/ExtensionJsonTests.cs`

**Interfaces:**
- Produces：
  - `ExtensionDescriptorKnowledge { string Namespace; string Scope /* "document" | "component" */; LocalizedText Titles; List<ExtensionFieldDescriptorKnowledge> Fields }`
  - `ExtensionFieldDescriptorKnowledge { string Name; string Type; LocalizedText Titles }`，`Type` ∈ `string`、`number`、`boolean`、`id`、`string[]`、`number[]`、`id[]`
  - `ExtensionEntryKnowledge { string Namespace; List<ExtensionFieldValueKnowledge> Fields }`
  - `ExtensionFieldValueKnowledge { string Name; string Type; List<string> Values }`（标量取 `Values[0]`；数字为不变文化文本；布尔为 `true`/`false`）
  - `KnowledgeDocument.ExtensionDescriptors`、`KnowledgeDocument.Extensions`（文档级）、`ComponentKnowledge.Extensions`
  - `internal static class ExtensionJson`：`WriteDescriptors(JsonOut, List<ExtensionDescriptorKnowledge>)`、`WriteEntries(JsonOut, string name, List<ExtensionEntryKnowledge>)`、
    `ReadDescriptors(JsonElement)`、`ReadEntries(JsonElement, IReadOnlyList<ExtensionDescriptorKnowledge>)`（值类型取自描述；无描述时按 JSON 类型推断为 `string`/`number`/`boolean` 或其数组）
- 写出位置：顶层 `extensionDescriptors` 在 `globalTokens` 之后，顶层 `extensions` 最后；组件 `extensions` 在 `obsolete` 之后；均在为空时省略。
  `extensions` 为对象，命名空间按序数排序，字段按列表顺序。

- [x] **Step 1: 写失败测试**：`ExtensionsAreOmittedWhenEmpty`、`DescriptorsAndValuesRoundTrip`（用 schema 中 `atomui.charts` 示例，断言 JSON 片段
  `"seriesKinds": [` 与 `"defaultSeries": "T:AtomUI.Charts.LineSeries"`）、`ExtensionValuesUseJsonTypesAndInvariantCulture`
  （`CultureInfo.CurrentCulture = new("de-DE")`，`number` 值 `"1.5"` 写为 `1.5`，`boolean` 写为 `true`）。
- [x] **Step 2: 运行确认失败。**
- [x] **Step 3: 实现模型与 `ExtensionJson`，接入清单写出器与读取器。**
- [x] **Step 4: 运行 Knowledge 与 SourceGeneration 测试**，Expected：全绿。

### Task 4: `token-values.json` 模型、读写与校验

**Files:**
- Create: `Model/TokenValuesDocument.cs`、`Model/TokenVariantKnowledge.cs`、`Model/TokenValueSetKnowledge.cs`、`Model/ControlTokenValuesKnowledge.cs`
- Create: `Json/TokenValuesJson.cs`（`Write` 跨目标；`Read` 仅 net10.0）、`Validation/TokenValuesValidator.cs`
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/TokenValuesJsonTests.cs`

**Interfaces:**
- Produces：
  - `TokenValuesDocument { int ContractVersion; List<TokenVariantKnowledge> Variants; List<TokenValueSetKnowledge> GlobalTokens; List<ControlTokenValuesKnowledge> ControlTokens }`
  - `TokenVariantKnowledge { string Id; List<KeyValuePair<string, string>> Dimensions; bool Featured }`
  - `TokenValueSetKnowledge { string Token; List<TokenVariantValueKnowledge> Values }`；`ControlTokenValuesKnowledge { string TokenSet; List<TokenValueSetKnowledge> Tokens }`
  - `public static class TokenValuesJson { string Write(TokenValuesDocument); TokenValuesDocument Read(string json); }`：缩进写出；
    `globalTokens` 与 `controlTokens` 为对象（键：Token 名 / Token 集 ID，序数排序），取值对象的键按 `variants` 顺序。
  - `public static class TokenValuesValidator { IReadOnlyList<string> Validate(TokenValuesDocument document); }`，诊断文本逐字：
    - `token-values: unsupported contractVersion '{n}'.`（只支持 `1`）
    - `token-values: variants is empty.`
    - `token-values: duplicate variant id '{id}'.`
    - `token-values: variant id '{id}' is not kebab-case.`（`^[a-z0-9]+(-[a-z0-9]+)*$`）
    - `token-values: value of '{token}' references undeclared variant '{variant}'.`（`{token}` 为全局 Token 名，或 `{TokenSet}/{Token}`）

- [x] **Step 1: 写失败测试**：`ContractExampleRoundTrips`（主题知识契约中的三组合示例）、`ValidatorAcceptsContractExample`、
  `ValidatorReportsUnsupportedVersion`、`ValidatorReportsEmptyVariants`、`ValidatorReportsDuplicateAndNonKebabIds`、`ValidatorReportsUndeclaredVariant`。
- [x] **Step 2: 运行确认失败。**
- [x] **Step 3: 实现模型、读写器与校验器。**
- [x] **Step 4: 运行 Knowledge 测试**，Expected：全绿。

### Task 5: 产品知识包核心与读写骨架

**Files:**
- Create: `Model/BundleDocument.cs`、`Model/BundleProvenance.cs`、`Model/BundleProduct.cs`（含 `BundleGroup`、`BundleLink`）、`Model/BundleAssembly.cs`、`Model/BundleDependency.cs`
- Create: `Json/BundleJsonWriter.cs`、`Json/BundleJsonReader.cs`（仅 net10.0）
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/BundleJsonTests.cs`

**Interfaces:**
- Produces：
  - `BundleDocument`：`int SchemaVersion = 1`、`BundleProvenance Provenance`、`BundleProduct Product`、`List<BundleAssembly> Assemblies`、`List<BundleDependency> Dependencies`、
    `List<ComponentKnowledge> Components`、`List<DataTypeKnowledge> DataTypes`、`List<EnumKnowledge> Enums`、`List<GlobalTokenKnowledge> GlobalTokens`、
    `List<TokenVariantKnowledge> TokenVariants`、`List<ExtensionDescriptorKnowledge> ExtensionDescriptors`、`List<ExtensionEntryKnowledge> Extensions`。
    `ExternalTokenValues`、`ExternalTypes`、`Guides`、`Rules`、`Examples` 五个属性连同其类型在 Task 7 加入。
  - `BundleProvenance { int Standard; string ConformanceLevel; string Product; string Version; string Repository; string? SourceCommit; ExtractorKnowledge Extractor; ExtractorKnowledge Tool; int? ThemeContract; string? SinceBase }`
  - `BundleProduct { string Id; List<string> Aliases; string DisplayName; LocalizedText Description; string DefaultLanguage; List<string> Languages; string Visibility; string? CarrierPackage; List<BundleGroup> Groups; List<BundleLink> RelatedDocs }`；
    `BundleGroup { string Id; LocalizedText Titles }`；`BundleLink { string Title; string Url }`
  - `BundleAssembly { string Name; string? PackageId; string? Version; List<XmlnsKnowledge> Xmlns }`；`BundleDependency { string PackageId; string Version; string? Product; string? ProductVersion }`
  - `public static class BundleJsonWriter { string Write(BundleDocument document); }`；`public static class BundleJsonReader { BundleDocument Read(string json); }`
- 顶层键顺序：`schemaVersion`、`provenance`、`product`、`assemblies`、`dependencies`、`components`、`dataTypes`、`enums`、`globalTokens`、`tokenVariants`、
  `externalTokenValues`、`externalTypes`、`guides`、`rules`、`examples`、`extensionDescriptors`、`extensions`。
  `provenance` 键顺序与 bundle-schema 示例一致：`standard`、`conformanceLevel`、`product`、`version`、`repository`、`sourceCommit`、`extractor`、`tool`、`themeContract`、`sinceBase`；
  `product`：`id`、`aliases`、`displayName`、`description`、`defaultLanguage`、`languages`、`visibility`、`carrierPackage`、`groups`、`relatedDocs`（`relatedDocs` 写为 `[{ "title", "url" }]`）。

- [x] **Step 1: 写失败测试**：`ProvenanceAndProductMatchSchemaExample`（以 bundle-schema 的 `provenance` 与 `product` 示例为期望，断言紧凑 JSON 中的键顺序与值）、
  `EmptyArraysAreOmitted`、`OutputIsCompactAndEndsWithSingleNewline`、`ReaderRejectsUnknownSchemaVersion`、`ReaderIgnoresUnknownProperties`、`RoundTripIsByteIdentical`。
- [x] **Step 2: 运行确认失败。**
- [x] **Step 3: 实现模型、写出器（`new JsonOut(indented: false)`）与读取器。**
- [x] **Step 4: 运行 Knowledge 测试**，Expected：全绿。

### Task 6: 知识包条目写出与读取

**Files:**
- Modify: `Json/BundleJsonWriter.cs`、`Json/BundleJsonReader.cs`
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/BundleEntriesJsonTests.cs`

**Interfaces:**
- Consumes: Task 2 的条目与成员模型及仅知识包属性；Task 3 的 `ExtensionJson`。
- 条目写出规则（相对知识清单的差异）：
  - `assembly` 紧随组件、数据类型与枚举的 `id`，全局 Token 使用其 `name` 作为身份字段；
  - `summary` 位于其在知识清单中的位置，写为对象：`LocalizedSummary` 存在时用它，否则当 `Summary` 存在时写 `{ "en": Summary }`；
  - `since`：属性与 Semantic Part 保持知识清单中的位置；其他类型位于 `obsolete` 之前，没有 `obsolete` 字段的类型位于末尾（Token 位于 `values` 之前）；
  - Token 与全局 Token 末尾写 `values`：对象，键为取值组合 ID（按列表顺序）；
  - 组件末尾依次为 `extensions`、`narrative` 或 `narrativeOf`；`narrative` 键顺序：`source`、`usage`、`notUsage`、`composition`、`pitfalls`、`alternatives`
    （`[{ "component", "when" }]`）、`examples`、`rules`、`references`；
  - 条目数组按 `id` 序数排序后写出，不修改调用方列表。

- [x] **Step 1: 写失败测试**：`ComponentNarrativeMatchesSchemaExample`（bundle-schema 的 `narrative` 示例）、`SummaryFallsBackToEnglishObject`、
  `SinceAndAssemblyPositions`、`TokenValuesKeyedByVariant`、`NarrativeOfReplacesNarrative`、`EntriesSortedByIdWithoutMutatingInput`、`EntriesRoundTrip`。
- [x] **Step 2: 运行确认失败。**
- [x] **Step 3: 实现条目写出与读取。**
- [x] **Step 4: 运行 Knowledge 测试**，Expected：全绿。

### Task 7: 知识包附属部分

**Files:**
- Create: `Model/ExternalTokenValuesKnowledge.cs`、`Model/ExternalTypeKnowledge.cs`、`Model/BundleGuide.cs`、`Model/BundleRule.cs`、`Model/BundleExample.cs`（含 `BundleExampleFile`）
- Modify: `Json/BundleJsonWriter.cs`、`Json/BundleJsonReader.cs`
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/BundleSectionsJsonTests.cs`

**Interfaces:**
- Produces：
  - `ExternalTokenValuesKnowledge { string TokenSet; string Product; string ProductVersion; List<TokenValueSetKnowledge> Values }`（JSON `values`：Token → 取值组合 → 值）
  - `ExternalTypeKnowledge { string Id; string Product; string ProductVersion }`
  - `BundleGuide { string Id; string Kind /* setup|theming|migration */; string? Version; string Source; LocalizedText Content; List<string> Examples; List<string> References }`
  - `BundleRule { string Id; string Level /* must|must-not */; LocalizedText Statement; string? BadExample; string? GoodExample; List<string> References }`
  - `BundleExample { string Id; LocalizedText Titles; List<BundleExampleFile> Files }`；`BundleExampleFile { string Path; string Language /* axaml|csharp */; string Content }`
- `guides`、`rules`、`examples` 按 `id` 序数排序；各对象键顺序与 bundle-schema 示例一致。

- [x] **Step 1: 写失败测试**：每个部分各一个与 schema 示例比对的测试（`ExternalTokenValuesMatchSchemaExample`、`ExternalTypeMatchesSchemaExample`、
  `GuideMatchesSchemaExample`、`RuleMatchesSchemaExample`、`ExampleMatchesSchemaExample`），加 `SectionsRoundTrip`。
- [x] **Step 2: 运行确认失败。**
- [x] **Step 3: 实现模型与读写。**
- [x] **Step 4: 运行 Knowledge 测试**，Expected：全绿。

### Task 8: 知识包结构校验器

**Files:**
- Create: `Validation/BundleValidator.cs`
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/BundleValidatorTests.cs`

**Interfaces:**
- Produces: `public static class BundleValidator { IReadOnlyList<string> Validate(BundleDocument bundle); }`，按 bundle-schema「结构校验」检查，诊断文本逐字：
  - `bundle: duplicate id '{id}' in {array}.`；`bundle: entry id '{id}' appears in more than one of components, dataTypes, enums.`
  - `bundle: '{field}' of '{owner}' references missing '{target}'.`（`assembly`、`narrativeOf`、`alternatives[].component`、`references`、`rules`、`examples`；
    `references` 可指向条目或成员 ID）
  - `bundle: language '{lang}' in {location} is not declared by the product.`（成员说明额外允许 `en`）
  - `bundle: values of '{token}' reference undeclared variant '{variant}'.`
  - `bundle: provenance product '{p}' does not match product id '{id}'.`；存在源程序集版本时，校验 `bundle: assembly '{name}' version '{v}' does not match provenance version '{p}'.`

- [x] **Step 1: 写失败测试**：`ValidBundleHasNoDiagnostics`（Task 5–7 的完整样例）以及上述每条诊断各一个用例。
- [x] **Step 2: 运行确认失败。**
- [x] **Step 3: 实现校验器。**
- [x] **Step 4: 运行 Knowledge 与 SourceGeneration 全部测试**

Run: `dotnet test tests/AtomUI.Tools.Agent.Knowledge.Tests/AtomUI.Tools.Agent.Knowledge.Tests.csproj --framework net10.0 && dotnet test tests/AtomUI.Tools.Agent.SourceGeneration.Tests/AtomUI.Tools.Agent.SourceGeneration.Tests.csproj --framework net10.0`
Expected: 全绿；`dotnet build src/AtomUI.Tools.Agent.Knowledge -c Release -warnaserror` 0 警告（M0 完成后含 AOT 分析器）。

- [x] **Step 5: 与 M0 Task 1 汇合后验收 AOT 读取（R1 放行门槛）**

AtomUI.Cli 以 AOT 发布并读取知识包，因此冒烟程序必须覆盖 `BundleJsonReader` 与 `TokenValuesJson.Read`：在
`tests/AtomUI.Tools.Agent.Knowledge.AotSmoke/Program.cs` 中增加一份最小知识包与 `token-values.json` 的往返比较。

M0 和 M1 的模型开发可以并行。此步由 M1 Task 8 负责，前置是 M0 Task 1 的冒烟程序与本计划的读写器。若模型先完成，将此步保留为待验，待两项产物齐备再执行。

Run: M0 Task 1 Step 4 的发布与运行命令，使用 R1 候选的 Knowledge 源码和依赖。

Expected: 知识清单、知识包和 Token 快照三种输入往返一致，0 个 AOT/trim 警告，退出码 0。记录候选提交、SDK、RID 与运行结果，供 R1 放行引用。

## 2026-12-05 执行与验收

**结论**　M1 通过。三种知识产物的模型、确定性读写与结构校验已完成。现有 SourceGeneration 继续使用 netstandard2.0 目标，读取器由 net10.0 目标提供。程序集源版本可用于合并前一致性校验，序列化后的版本只记录在 `provenance.version`。

验收基于 `release/1.0` 的 `7baa88a` 加本次工作区实现，运行环境为 macOS arm64、.NET SDK `10.0.403`。候选源码、测试及构建输入的指纹和原始命令日志见本地 `.artifacts/verification/m1/evidence.log`，文件级指纹见同目录 `inputs.sha256`。

| 检查 | 结果 |
| --- | --- |
| 计划用例与回归 | 全解决方案 349 项通过，0 失败、0 跳过。其中 Knowledge 38 项、SourceGeneration 170 项、Export 12 项、LLMsGenerator 129 项。先写用例合批确认旧实现缺少知识包类型，并单独复现 L1 译文覆盖英文原文后修复。 |
| Release 与 AOT 分析 | Knowledge 的 netstandard2.0 和 net10.0 Release 构建通过，0 警告、0 错误。 |
| NativeAOT 冒烟 | 完成 M0 Task 1 所需的冒烟入口。`osx-arm64` 发布通过，生成 Mach-O arm64 原生可执行文件。知识清单、产品知识包和 Token 快照的 UTF-8 往返均逐字节一致，程序退出码 0。 |

V0 与 M1 两项前置均已验收。M2 可按[路线图](2026-12-04-agent-docs-roadmap.md#m2-抽取宿主迁移)进入详细实施计划编写。
