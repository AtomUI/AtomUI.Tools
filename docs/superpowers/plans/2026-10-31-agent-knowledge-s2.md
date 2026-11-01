# S2 通用知识抽取包实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在 AtomUI.Tools 中实现并可打包三个通用包——`AtomUI.Tools.Agent.Annotations`、`AtomUI.Tools.Agent.Knowledge`、`AtomUI.Tools.Agent.SourceGeneration`——用 Roslyn 语义模型从任意 Avalonia 控件库源码抽取符合知识清单 schema v1 的通用事实，并提供 `ATOMUIAGENT001–008` Analyzer。

**Architecture:** `Annotations` 只含编译期标注；`Knowledge` 是无依赖的事实模型与确定性 JSON 写出器（net10.0 目标额外提供读取器）；`SourceGeneration` 提供生成器宿主基类 `AgentKnowledgeGenerator`、扩展点 `IKnowledgeContributor`、一组通用贡献者与 Analyzer，并自带一个 `DefaultAgentKnowledgeGenerator`。生成器在 `AtomUIAgentKnowledge=true` 时把整份知识清单写成生成代码中的 `const string`；AtomUI 主题体系的抽取（Semantic Part、Token、主题默认值）属于同一基础包，由后续 S2b 计划实现；本计划不含。

**Tech Stack:** C#；`netstandard2.0`（Roslyn 组件与模型）+ `net10.0`（读取器、测试）；Microsoft.CodeAnalysis.CSharp 5.0.0、Microsoft.CodeAnalysis.Analyzers 5.3.0（与 AtomUIV6 一致）；测试 xunit.v3 + Shouldly，测试中以 Avalonia 12.1.4 程序集作为元数据引用。测试命令：`dotnet test tests/<Project>.Tests/<Project>.Tests.csproj --framework net10.0`（可加 `--filter "FullyQualifiedName~<类名>"`）。

**Spec:** `docs/superpowers/specs/2026-10-31-atomui-agent-docs-standard-design.md`；正式契约（实现必须逐条符合）：`docs/reference/agent-docs/knowledge-model.md`（本计划实现 K 编号见各任务）、`docs/reference/agent-docs/code-conventions.md`、`docs/reference/agent-docs/knowledge-schema.md`、`docs/tools/agent-knowledge/overview.md`。

## Global Constraints

- **禁止 git commit / amend / rebase / stash 等任何写 git 的操作**；全部任务完成后统一交用户审查，得到明确指令后才提交。每个任务以「全量测试绿」收尾。
- 包与项目名：`AtomUI.Tools.Agent.Annotations`、`AtomUI.Tools.Agent.Knowledge`、`AtomUI.Tools.Agent.SourceGeneration`；命名空间与项目名一致，符合工程规范「命名空间根为 `AtomUI.Tools.<ToolName>`」。版本来自 `build/Versions.props` 新增的 `AgentKnowledgeVersion`（`1.0.0`）。
- Roslyn 组件：`netstandard2.0`、`IsRoslynComponent=true`、`EnforceExtendedAnalyzerRules=true`；分析器程序集中**不得**依赖 System.Text.Json 或任何非 Roslyn 宿主自带的程序集。
- Roslyn 版本固定 Microsoft.CodeAnalysis.CSharp `5.0.0`、Microsoft.CodeAnalysis.Analyzers `5.3.0`；Avalonia（仅测试）`12.1.4`；全部走中央包管理。
- 标注 Attribute 全部 `[Conditional("ATOMUI_AGENT_KNOWLEDGE")]`，命名空间 `AtomUI.Tools.Agent`。
- 开关：MSBuild `AtomUIAgentKnowledge`（生成器读 `build_property.AtomUIAgentKnowledge`，值为 `true`（忽略大小写）才启用）；生成器选择：`build_property.AtomUIAgentKnowledgeGenerator`，空或 `default` 时 `DefaultAgentKnowledgeGenerator` 运行，否则只有 `GeneratorId` 相同的产品层生成器运行。
- 输出：hint name `AtomUIAgentKnowledge.g.cs`；命名空间 `AtomUI.Tools.Agent.Generated.<程序集名中非字母数字字符替换为 _>`；`internal static class AtomUIAgentKnowledgeManifest { public const string Json = @"…"; }`。
- 知识清单 JSON：UTF-8、LF、两空格缩进、末尾换行；属性顺序与 `knowledge-schema.md` 示例一致；`null` 的可选属性省略；`bool` 总是写出；集合总是写出（可为 `[]`），`values` 为空时省略；非 ASCII 字符原样输出，只转义 `"`、`\` 与 U+0000–U+001F。
- 标识符为 .NET 文档注释 ID（`T:`/`P:`/`E:`/`M:`/`F:`），用 `ISymbol.GetDocumentationCommentId()`；外部程序集声明者写 `<ID>@<程序集版本 Major.Minor.Build>`。
- 成员排序：先组件自身类型，再按基类链由近到远；同一声明类型内按名称序数排序（与源文件顺序无关）。
- 代码风格：文件顶部 using、4 空格缩进、`StringComparison.Ordinal`、`WarningsAsErrors: Nullable`；netstandard2.0 项目不用 `record`/`init`（无 IsExternalInit），用普通类。

## Review Focus

- `AddOwner` 的源注册位于元数据程序集（无语法树）时，属性仍应出现、带类型、`defaults` 为空，不抛异常 → Task 5 测试 `AddOwnerFromMetadataAssemblyHasNoDefaults`。
- partial 组件的成员分散在多个文件时，交换文件顺序结果逐字节相同 → Task 5 测试 `PartialMembersAreOrderIndependent`。
- XML 注释含多行、`<see cref>`、`<c>`、XML 实体时，`summary` 规范为单行纯文本（cref 渲染为短名） → Task 4 测试 `SummaryIsNormalizedToSingleLine`。
- 默认值表达式含引号、反斜杠或换行（如 `"a\"b"`）时，输出仍是合法 JSON → Task 2 测试 `EscapesQuotesBackslashesAndControlChars`。
- 组件没有任何 XML 注释或公共成员时，仍输出该组件，`summary` 属性被省略而非写 `null` → Task 4 测试 `ComponentWithoutDocsOmitsSummary`。

---

### Task 1: 工程脚手架与 Annotations

**Files:**
- Create: `src/AtomUI.Tools.Agent.Annotations/AtomUI.Tools.Agent.Annotations.csproj`、`AgentComponentAttribute.cs`、`AgentComponentKind.cs`、`AgentItemDataAttribute.cs`、`AgentDataTypeAttribute.cs`、`AgentIgnoreAttribute.cs`
- Create: `src/AtomUI.Tools.Agent.Knowledge/AtomUI.Tools.Agent.Knowledge.csproj`（空骨架，Task 2 填充）
- Create: `src/AtomUI.Tools.Agent.SourceGeneration/AtomUI.Tools.Agent.SourceGeneration.csproj`（空骨架）
- Create: `tests/AtomUI.Tools.Agent.Knowledge.Tests/AtomUI.Tools.Agent.Knowledge.Tests.csproj`、`tests/AtomUI.Tools.Agent.SourceGeneration.Tests/AtomUI.Tools.Agent.SourceGeneration.Tests.csproj`
- Modify: `AtomUI.Tools.slnx`、`Directory.Packages.props`、`build/Versions.props`
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/AnnotationsTests.cs`

**Interfaces:**
- Produces（命名空间 `AtomUI.Tools.Agent`，全部 `public sealed`，带 `[Conditional("ATOMUI_AGENT_KNOWLEDGE")]`）：
  - `AgentComponentAttribute(string category)`：`string Category { get; }`、`AgentComponentKind Kind { get; set; } = Control`；`[AttributeUsage(Class, Inherited = false)]`
  - `enum AgentComponentKind { Control, Item, Service, Helper }`
  - `AgentItemDataAttribute(Type dataType)`：`Type DataType { get; }`、`string ItemsProperty { get; set; } = "ItemsSource"`；`[AttributeUsage(Class, AllowMultiple = true, Inherited = false)]`
  - `AgentDataTypeAttribute()`：`[AttributeUsage(Class | Struct | Interface, Inherited = false)]`
  - `AgentIgnoreAttribute()`：`[AttributeUsage(Class | Struct | Interface | Property | Field | Event | Method, Inherited = false)]`
- 项目约定：三个 src 项目 `Version=$(AgentKnowledgeVersion)`、`IsPackable=true`；`SourceGeneration` 设 `IsRoslynComponent`、`EnforceExtendedAnalyzerRules`、`IncludeBuildOutput=false`、`SuppressDependenciesWhenPacking=true`（打包细节在 Task 9）；测试项目沿用现有测试 csproj 形态，`SourceGeneration.Tests` 额外 `PackageReference Avalonia`、`Microsoft.CodeAnalysis.CSharp`，并以普通 `ProjectReference` 引用 `SourceGeneration`、`Knowledge`、`Annotations`（测试直接实例化生成器与 Analyzer）。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void AnnotationsAreConditionalAndScoped()
{
    foreach (var type in new[] { typeof(AgentComponentAttribute), typeof(AgentItemDataAttribute), typeof(AgentDataTypeAttribute), typeof(AgentIgnoreAttribute) })
        type.GetCustomAttributes<ConditionalAttribute>().Single().ConditionString.ShouldBe("ATOMUI_AGENT_KNOWLEDGE");
    new AgentComponentAttribute("general").Kind.ShouldBe(AgentComponentKind.Control);
    new AgentItemDataAttribute(typeof(object)).ItemsProperty.ShouldBe("ItemsSource");
    typeof(AgentItemDataAttribute).GetCustomAttribute<AttributeUsageAttribute>()!.AllowMultiple.ShouldBeTrue();
}
```

- [ ] **Step 2: 跑测试确认失败** — `dotnet test tests/AtomUI.Tools.Agent.Knowledge.Tests/AtomUI.Tools.Agent.Knowledge.Tests.csproj --framework net10.0`，Expected：编译失败（类型未定义）。
- [ ] **Step 3: 实现** 脚手架与 Attribute；`Directory.Packages.props` 加 `Microsoft.CodeAnalysis.CSharp 5.0.0`、`Microsoft.CodeAnalysis.Analyzers 5.3.0`、`Avalonia 12.1.4`；slnx 加 5 个项目。
- [ ] **Step 4: 跑全量测试确认绿** — `dotnet build AtomUI.Tools.slnx` 0 警告，两个新测试项目与既有 LLMsGenerator 测试全部 PASS。

---

### Task 2: 事实模型与确定性 JSON

（模型覆盖 K1–K26 的全部代码来源字段）

**Files:**
- Create: `src/AtomUI.Tools.Agent.Knowledge/Model/*.cs`（每个类型一个文件）、`KnowledgeJsonWriter.cs`、`KnowledgeJsonReader.cs`（`#if NET`）
- Modify: `src/AtomUI.Tools.Agent.Knowledge/AtomUI.Tools.Agent.Knowledge.csproj`（`TargetFrameworks` = `netstandard2.0;net10.0`）
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/KnowledgeJsonTests.cs`

**Interfaces:**
- Produces（命名空间 `AtomUI.Tools.Agent.Knowledge`，普通可变类，集合属性初始化为空 `List<>`，可选标量为可空）：
  - `KnowledgeDocument`：`SchemaVersion`(=1)、`Assembly`、`Extractor`、`Dependencies`、`Xmlns`、`Components`、`DataTypes`、`Enums`、`GlobalTokens`、`TokenAlgorithms`
  - `AssemblyKnowledge { Name; PackageId?; Version? }`、`ExtractorKnowledge { Name; Version }`、`DependencyKnowledge { PackageId; Version }`、`XmlnsKnowledge { Uri; Prefix?; ClrNamespaces }`
  - `ComponentKnowledge { Id; Name; Kind; Category; Namespace; Summary?; BaseTypes; NameConflicts; ContentProperty?; Properties; Events; Methods; ItemData; PseudoClasses; SemanticParts; TemplateParts; ControlTokens?; Obsolete? }`
  - `PropertyKnowledge { Id; Name; Kind; Type; DeclaredBy; Access; BindingMode?; Inherits; Defaults; TemplateOf?; DependsOn; Summary?; Since?; Obsolete? }`、`DefaultValueKnowledge { Source; Value?; Condition?; TokenRef? }`
  - `EventKnowledge { Id; Name; Kind; ArgsType; Cancelable; DeclaredBy; Summary? }`、`MethodKnowledge { Id; Name; Static; Signature; DeclaredBy; Summary? }`
  - `ItemDataKnowledge { ItemsProperty; DataType; Implementations }`、`PseudoClassKnowledge { Name; Summary? }`、`TemplatePartKnowledge { Name; Type; Stability }`
  - `SemanticPartKnowledge { Name; SelectorClass; StyleType?; ContractType?; Cardinality?; Customization?; CrossVisualRoot; RuntimeCreated; Since? }`
  - `ControlTokensKnowledge { Identity; KindType; Tokens }`、`TokenKnowledge { Name; Type; Summary?; Expression?; Values }`、`GlobalTokenKnowledge { Name; Layer; Type; Summary?; Expression?; Values }`（`Values` 为 `List<TokenValueKnowledge { Algorithm; Value }>`，按 `TokenAlgorithms` 顺序写成对象）
  - `DataTypeKnowledge { Id; Name; Kind; Namespace; Summary?; Properties; Implements }`、`EnumKnowledge { Id; Name; Namespace; Flags; Summary?; Members }`、`EnumMemberKnowledge { Id; Name; Value(long); Summary? }`、`ObsoleteKnowledge { Message; Replacement? }`
  - `public static class KnowledgeJsonWriter { public static string Write(KnowledgeDocument document); }`
  - `public static class KnowledgeJsonReader { public static KnowledgeDocument Read(string json); }`（仅 net10.0；`schemaVersion` 非 1 抛 `InvalidOperationException("Unsupported agent facts schemaVersion '<n>'.")`）

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void WritesPropertiesInSchemaOrderAndOmitsNulls()
{
    var json = KnowledgeJsonWriter.Write(SampleDocument());   // 测试内辅助：含 1 组件、1 属性（Summary=null）、1 枚举
    json.ShouldStartWith("{\n  \"schemaVersion\": 1,\n  \"assembly\": {");
    TopLevelNames(json).ShouldBe(["schemaVersion","assembly","extractor","dependencies","xmlns","components","dataTypes","enums","globalTokens","tokenAlgorithms"]);
    json.ShouldNotContain("null");
    json.ShouldContain("\"inherits\": false");
    json.ShouldEndWith("}\n");
    json.ShouldNotContain("\r");
}

[Fact] public void EscapesQuotesBackslashesAndControlChars()      // Review Focus
{
    var doc = SampleDocument(defaultValue: "\"a\\\"b\"\n\t", summary: "按钮 <ok>");
    var json = KnowledgeJsonWriter.Write(doc);
    JsonDocument.Parse(json);                                    // 合法 JSON
    json.ShouldContain("按钮 <ok>");                              // 非 ASCII 原样
    json.ShouldContain("\\n");
}

[Fact] public void WriterIsDeterministicAndRoundTrips()
{
    var a = KnowledgeJsonWriter.Write(SampleDocument());
    KnowledgeJsonWriter.Write(KnowledgeJsonReader.Read(a)).ShouldBe(a);
}

[Fact] public void ReaderRejectsUnknownSchemaVersion()
    => Should.Throw<InvalidOperationException>(() => KnowledgeJsonReader.Read("{\"schemaVersion\": 2}")).Message.ShouldContain("schemaVersion '2'");

[Fact] public void TokenValuesFollowAlgorithmOrder()
{
    // TokenAlgorithms = [default, dark, compact]，Values 以 compact、default 乱序加入 → 输出对象键顺序 default, compact；Values 为空 → 无 "values" 属性
}
```

- [ ] **Step 2: 跑测试确认失败**（编译失败）。
- [ ] **Step 3: 实现** 模型与手写写出器（基于 `StringBuilder` 的缩进写出器，按 schema 顺序逐字段输出；`long`/`int` 用 InvariantCulture）；读取器用 `System.Text.Json.JsonDocument` 映射回模型。
- [ ] **Step 4: 跑全量测试确认绿**。

---

### Task 3: 生成器宿主、开关与输出

**Files:**
- Create: `src/AtomUI.Tools.Agent.SourceGeneration/AgentKnowledgeGenerator.cs`、`DefaultAgentKnowledgeGenerator.cs`、`IKnowledgeContributor.cs`、`KnowledgeContext.cs`、`KnowledgeBuilder.cs`、`KnowledgeOptions.cs`、`ManifestSourceWriter.cs`
- Create: `tests/AtomUI.Tools.Agent.SourceGeneration.Tests/GeneratorHarness.cs`（测试辅助）、`GeneratorHostTests.cs`

**Interfaces:**
- Consumes: Task 2 模型与 `KnowledgeJsonWriter.Write`。
- Produces（命名空间 `AtomUI.Tools.Agent.SourceGeneration`）：
  - `public abstract class AgentKnowledgeGenerator : IIncrementalGenerator`：`protected abstract string GeneratorId { get; }`、`protected virtual IReadOnlyList<IKnowledgeContributor> CreateContributors() => Array.Empty<…>()`；`Initialize` 组合 `AnalyzerConfigOptionsProvider`、`CompilationProvider`、`AdditionalTextsProvider.Collect()`；读取开关后若未启用或 `GeneratorId` 不匹配立即返回，不做语义分析。执行顺序：内置通用贡献者（Task 4–7，按 Id 固定顺序）→ `CreateContributors()` 返回的产品贡献者。
  - `[Generator(LanguageNames.CSharp)] public sealed class DefaultAgentKnowledgeGenerator : AgentKnowledgeGenerator`（`GeneratorId => "default"`）
  - `public interface IKnowledgeContributor { string Id { get; } void Contribute(KnowledgeContext context, KnowledgeBuilder facts); }`
  - `public sealed class KnowledgeContext { Compilation Compilation; KnowledgeOptions Options; ImmutableArray<AdditionalText> AdditionalFiles; CancellationToken CancellationToken; }`
  - `public sealed class KnowledgeOptions { bool Enabled; string GeneratorId; string? PackageId; string? Version; IReadOnlyList<string> DependencyPrefixes; static KnowledgeOptions From(AnalyzerConfigOptions globalOptions); }`（`DependencyPrefixes` 来自 `build_property.AtomUIAgentKnowledgeDependencyPrefixes`，分号分隔，缺省 `["AtomUI."]`）
  - `public sealed class KnowledgeBuilder { KnowledgeDocument Document { get; } ComponentKnowledge? FindComponent(string id); }`
  - `GeneratorHarness`（测试）：`static GeneratorRunResult Run(IIncrementalGenerator generator, IEnumerable<(string Path, string Source)> sources, IDictionary<string,string> globalOptions, IEnumerable<AdditionalText>? additionalFiles = null)`、`static KnowledgeDocument? ReadKnowledge(GeneratorRunResult result)`（从 `AtomUIAgentKnowledge.g.cs` 取出常量反转义后 `KnowledgeJsonReader.Read`）；编译使用 `DocumentationMode.Parse`，元数据引用 = 运行时可信程序集 + Avalonia 程序集 + `AtomUI.Tools.Agent.Annotations`。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void DisabledByDefaultProducesNoSource()
    => GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), Sources(), new Dictionary<string,string>()).GeneratedSources.ShouldBeEmpty();

[Fact] public void EnabledProducesManifestConstant()
{
    var result = GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), Sources(), Enabled());
    var source = result.GeneratedSources.Single();
    source.HintName.ShouldBe("AtomUIAgentKnowledge.g.cs");
    source.SourceText.ToString().ShouldContain("namespace AtomUI.Tools.Agent.Generated.FixtureLib");
    source.SourceText.ToString().ShouldContain("internal static class AtomUIAgentKnowledgeManifest");
    var facts = GeneratorHarness.ReadKnowledge(result)!;
    facts.Assembly.Name.ShouldBe("FixtureLib");
    facts.Assembly.PackageId.ShouldBe("Fixture.Package");
    facts.Extractor.Name.ShouldBe("AtomUI.Tools.Agent.SourceGeneration");
}

[Fact] public void ProductGeneratorIdDisablesDefaultGenerator()
{
    var options = Enabled(("build_property.AtomUIAgentKnowledgeGenerator", "atomui"));
    GeneratorHarness.Run(new DefaultAgentKnowledgeGenerator(), Sources(), options).GeneratedSources.ShouldBeEmpty();
    GeneratorHarness.Run(new FakeProductGenerator(), Sources(), options).GeneratedSources.Count.ShouldBe(1);   // GeneratorId => "atomui"
}

[Fact] public void ProductContributorsRunInOrder()
{
    // FakeProductGenerator.CreateContributors() 返回两个贡献者：第一个向 Document.Components 加入 Id="T:Fixture.Manual" 的组件，
    // 第二个用 FindComponent("T:Fixture.Manual") 取到它并追加 SemanticPartKnowledge{Name="icon"} → 输出 JSON 中该组件含 icon
}

[Fact] public void ConditionalAnnotationsAreVisibleWithoutSymbol()
{
    // 不定义 ATOMUI_AGENT_KNOWLEDGE；组件带 [AgentComponent("general")] → 仍被发现
}
```

（`Enabled(...)` 返回含 `build_property.AtomUIAgentKnowledge=true`、`build_property.PackageId=Fixture.Package`、`build_property.Version=1.2.3` 的字典；`Sources()` 至少含一个 `[AgentComponent]` 组件。`ConditionalAnnotationsAreVisibleWithoutSymbol` 在本任务只断言 `compilation` 中该类型的 `GetAttributes()` 含 `AgentComponentAttribute`；组件被写入知识清单由 Task 4 断言。）

- [ ] **Step 2: 跑测试确认失败**。
- [ ] **Step 3: 实现**。`ManifestSourceWriter` 把 JSON 写成 C# verbatim 字符串（`"` → `""`）；命名空间段按全局约束清洗。若 `ConditionalAnnotationsAreVisibleWithoutSymbol` 通过，则「开启时定义 `ATOMUI_AGENT_KNOWLEDGE`」不再需要——在 Task 9 文档同步中删除工具文档的该行。
- [ ] **Step 4: 跑全量测试确认绿**。

---

### Task 4: 组件发现与身份事实

（实现 K1 K2 K4 K5 K9）

**Files:**
- Create: `src/AtomUI.Tools.Agent.SourceGeneration/Contributors/AssemblyContributor.cs`、`ComponentContributor.cs`；`Symbols/SymbolIds.cs`、`Symbols/DocComments.cs`、`Symbols/WellKnownTypes.cs`
- Test: `tests/AtomUI.Tools.Agent.SourceGeneration.Tests/ComponentKnowledgeTests.cs`、`Fixtures/*.cs`（作为字符串嵌入的 fixture 源码）

**Interfaces:**
- Consumes: Task 3 宿主。
- Produces（`internal` 即可，供后续贡献者复用）：
  - `SymbolIds.Of(ISymbol symbol, Compilation compilation) -> string`：源码符号返回文档注释 ID；元数据符号追加 `@<Major.Minor.Build>`。
  - `DocComments.Summary(ISymbol symbol) -> string?`：取 `<summary>`，空白折叠为单个空格并去首尾，`<see cref="T:X.Y"/>`/`<see cref="P:X.Y.Z"/>` 渲染为最后一段短名，`<c>`、`<paramref>` 取文本或 `name`，`<see langword="null"/>` 渲染为 `null`；无注释返回 `null`。
  - `WellKnownTypes`：按元数据名解析 `Avalonia.AvaloniaProperty`、`Avalonia.Controls.Control`、`Avalonia.Controls.ItemsControl`、`Avalonia.Interactivity.RoutedEvent`、`Avalonia.Metadata.ContentAttribute`、`DependsOnAttribute`、`XmlnsDefinitionAttribute`、`XmlnsPrefixAttribute`、`Avalonia.Controls.Metadata.PseudoClassesAttribute`、`TemplatePartAttribute`、`AtomUI.Tools.Agent.*Attribute`。
- 规则：
  - 组件 = 本程序集内带 `[AgentComponent]` 的类型；`kind` 由枚举名小写；`category` 原值；组件按 `id` 序数排序。
  - `baseTypes` = 从直接基类开始逐级向上，直到并包含 `Avalonia.Controls.Control`；`Control` 之上的类型不列出。非控件组件（`service`、`helper`）列出直接基类到 `object` 之前。
  - `nameConflicts`：在 `Avalonia.Controls`、`Avalonia.Controls.Primitives`、`Avalonia.Controls.Presenters` 三个命名空间中查找同名类型，存在则写其 `T:` ID（不带版本）。
  - `xmlns`：本程序集 `[assembly: XmlnsDefinition(uri, clrNs)]` 按 uri 聚合，`[XmlnsPrefix(uri, prefix)]` 填 `prefix`，`clrNamespaces` 序数排序。
  - `dependencies`：引用程序集中名称以任一 `DependencyPrefixes` 开头者，`version` 为程序集版本 `Major.Minor.Build`，按名称排序。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void DiscoversAnnotatedComponentsWithIdentity()
{
    var facts = Run(Fixture.Basic);   // FakeButton : Avalonia.Controls.Button，[AgentComponent("general")]，带 <summary>
    var c = facts.Components.Single(x => x.Name == "FakeButton");
    (c.Id, c.Kind, c.Category, c.Namespace).ShouldBe(("T:Fixture.FakeButton", "control", "general", "Fixture"));
    c.Summary.ShouldBe("A fake button.");
    c.BaseTypes.First().ShouldStartWith("T:Avalonia.Controls.Button@12.1.");
    c.NameConflicts.ShouldBe(["T:Avalonia.Controls.Button"]);
    facts.Components.ShouldNotContain(x => x.Name == "InternalHelper");   // 无 [AgentComponent]
}

[Fact] public void SummaryIsNormalizedToSingleLine()                 // Review Focus
    => Run(Fixture.Docs).Components.Single().Summary.ShouldBe("Shows Items of type FakeItem; use null to reset & retry.");
    // 源注释：多行 + <see cref="P:Fixture.FakeList.Items"/> + <see cref="T:Fixture.FakeItem"/> + <see langword="null"/> + &amp;

[Fact] public void ComponentWithoutDocsOmitsSummary()                 // Review Focus
{
    var facts = Run(Fixture.Undocumented);
    facts.Components.Single().Summary.ShouldBeNull();
    GeneratedJson(Fixture.Undocumented).ShouldNotContain("\"summary\"");
}

[Fact] public void CollectsXmlnsAndDependencies()
{
    var facts = Run(Fixture.Basic);      // [assembly: XmlnsDefinition("https://fake.net","Fixture")] + [assembly: XmlnsPrefix("https://fake.net","fk")]
    facts.Xmlns.Single().Prefix.ShouldBe("fk");
    facts.Xmlns.Single().ClrNamespaces.ShouldBe(["Fixture"]);
}
```

- [ ] **Step 2: 跑测试确认失败**。
- [ ] **Step 3: 实现**。
- [ ] **Step 4: 跑全量测试确认绿**。

---

### Task 5: 属性事实

（实现 K15 K16-register/override K19 K22 K26-obsolete）

**Files:**
- Create: `src/AtomUI.Tools.Agent.SourceGeneration/Contributors/PropertyContributor.cs`、`Symbols/AvaloniaPropertyResolver.cs`、`Symbols/ObsoleteParser.cs`
- Test: `tests/AtomUI.Tools.Agent.SourceGeneration.Tests/PropertyKnowledgeTests.cs`、`Fixtures/Properties*.cs`

**Interfaces:**
- Consumes: Task 4 `SymbolIds`、`DocComments`、`WellKnownTypes`。
- Produces：
  - `AvaloniaPropertyResolver.Resolve(IFieldSymbol field, Compilation compilation) -> ResolvedProperty?`，`ResolvedProperty { string Name; string Kind; ITypeSymbol ValueType; string? DefaultExpression; string? BindingMode; bool Inherits; bool ReadOnly; IFieldSymbol SourceField; }`：用 `SemanticModel.GetOperation` 取初始化器的 `IInvocationOperation`，按 `IParameterSymbol.Name` 读取实参（`name`、`defaultValue`、`inherits`、`defaultBindingMode`）；`AddOwner<T>()` 沿接收者字段递归到源注册；源注册在元数据中时 `DefaultExpression` 为 `null`、`Name` 取字段名去掉 `Property` 后缀、`Kind` 由字段类型推断。
  - `ObsoleteParser.Parse(AttributeData attribute) -> ObsoleteKnowledge`：消息匹配 `^Use (.+) instead\.$` 或 `^Removed in \S+; use (.+) instead\.$` 时，`Replacement` 为捕获组原文。
- 规则（对组件自身与基类链每个类型）：
  - 收集 `public static readonly` 且类型派生自 `AvaloniaProperty` 的字段；`kind`：`StyledProperty<>`→`styled`、`DirectProperty<,>`→`direct`、`AttachedProperty<>`→`attached`。
  - `name` 取自注册实参常量值；`id` 为 CLR 包装属性的 `P:` ID（存在时），否则字段的 `F:` ID。
  - `defaults`：`register`（`DefaultExpression` 规范化空白后的原文；无实参则不加）；随后查组件类型及其源码基类静态构造函数中的 `<Field>.OverrideDefaultValue<TOwner>(v)` 与 `OverrideMetadata<TOwner>(new StyledPropertyMetadata<T>(v))`，`TOwner` 为组件或其基类时加 `override`，离组件最近者在后。
  - `access`：DirectProperty 注册无 setter 或包装无 setter → `read-only`，否则 `read-write`；`bindingMode` 为实参枚举成员名（无实参省略）；`inherits` 为实参常量（缺省 `false`）。
  - `summary`：优先包装属性的 `<summary>`，其次字段的。
  - CLR 属性：**仅源码类型**中 `public` 实例属性，不是 Avalonia 属性包装、未被 `[AgentIgnore]`，`kind=clr`，`access` 依 setter（`init` → `init-only`）。外部程序集只收 Avalonia 属性字段，不收纯 CLR 属性。
  - `templateOf`：属性名以 `Template` 结尾、类型实现 `Avalonia.Controls.Templates.IDataTemplate` 且同组件存在去掉后缀的属性 → 该属性 ID。
  - `dependsOn`：`[DependsOn(name)]` 的名称列表；`ContentProperty`：带 `[Content]` 的属性 ID（就近优先）。
  - `[AgentIgnore]` 的字段或包装属性跳过；`obsolete` 来自包装属性或字段的 `[Obsolete]`。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void StyledPropertyWithRegisterDefault()
{
    var p = Prop(Fixture.Properties, "FakeButton", "IconPlacement");
    (p.Kind, p.Type, p.Access, p.Inherits).ShouldBe(("styled", "Fixture.IconPlacement", "read-write", false));
    p.Defaults.Single().ShouldSatisfyAllConditions(d => d.Source.ShouldBe("register"), d => d.Value.ShouldBe("IconPlacement.Start"));
    p.Id.ShouldBe("P:Fixture.FakeButton.IconPlacement");
    p.DeclaredBy.ShouldBe("T:Fixture.FakeButton");
}

[Fact] public void AddOwnerResolvesSharedRegistrationAndOverride()
{
    var p = Prop(Fixture.Properties, "FakeSpace", "SizeType");     // SharedSize.SizeTypeProperty.AddOwner<FakeSpace>()，默认 Middle；静态构造 OverrideDefaultValue<FakeSpace>(Small)
    p.Defaults.Select(d => (d.Source, d.Value)).ShouldBe([("register", "SizeType.Middle"), ("override", "SizeType.Small")]);
}

[Fact] public void AddOwnerFromMetadataAssemblyHasNoDefaults()      // Review Focus
{
    var p = Prop(Fixture.Properties, "FakeButton", "Foreground");   // TemplatedControl.ForegroundProperty（Avalonia 元数据），经基类链收集
    p.Defaults.ShouldBeEmpty();
    p.DeclaredBy.ShouldStartWith("T:Avalonia.Controls.Primitives.TemplatedControl@12.1.");
    p.Type.ShouldBe("Avalonia.Media.IBrush?");
}

[Fact] public void DirectReadOnlyAttachedAndStringLiteralNames()
{
    Prop(Fixture.Properties, "FakeList", "IsValid").Access.ShouldBe("read-only");                 // RegisterDirect 无 setter
    var tip = Prop(Fixture.Properties, "FakeTip", "Tip");                                         // RegisterAttached<FakeTip, Control, string?>("Tip")
    (tip.Kind, tip.Id).ShouldBe(("attached", "F:Fixture.FakeTip.TipProperty"));
    Prop(Fixture.Properties, "FakeTag", "Text").Kind.ShouldBe("styled");                         // 单行写法 public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
}

[Fact] public void ClrPropertiesTemplatePairsContentDependsOnObsoleteIgnore()
{
    Prop(Fixture.Properties, "FakeSelect", "Filter").Kind.ShouldBe("clr");                        // public Func<object, bool>? Filter { get; set; }
    Prop(Fixture.Properties, "FakeCard", "ExtraTemplate").TemplateOf.ShouldBe("P:Fixture.FakeCard.Extra");
    Component(Fixture.Properties, "FakeCard").ContentProperty.ShouldBe("P:Fixture.FakeCard.Body");
    Prop(Fixture.Properties, "FakeCard", "Extra").DependsOn.ShouldBe(["ExtraTemplate"]);
    var old = Prop(Fixture.Properties, "FakeButton", "LegacyType");                               // [Obsolete("Use Color instead.")]
    old.Obsolete!.Replacement.ShouldBe("Color");
    Component(Fixture.Properties, "FakeButton").Properties.ShouldNotContain(x => x.Name == "InternalState");   // [AgentIgnore]
}

[Fact] public void PartialMembersAreOrderIndependent()             // Review Focus
    => Json(Fixture.PartialA, Fixture.PartialB).ShouldBe(Json(Fixture.PartialB, Fixture.PartialA));
```

- [ ] **Step 2: 跑测试确认失败**。
- [ ] **Step 3: 实现**。
- [ ] **Step 4: 跑全量测试确认绿**。

---

### Task 6: 事件与方法事实

（实现 K17 K18 K19）

**Files:**
- Create: `src/AtomUI.Tools.Agent.SourceGeneration/Contributors/EventContributor.cs`、`MethodContributor.cs`
- Test: `tests/AtomUI.Tools.Agent.SourceGeneration.Tests/EventMethodKnowledgeTests.cs`

**Interfaces:**
- Consumes: Task 4/5 辅助。
- 规则：
  - 路由事件：`public static readonly` 且类型派生自 `RoutedEvent` 的字段（源码与基类链的元数据类型都收）；名称取 `RoutedEvent.Register<,>` 的名称实参常量（元数据中取字段名去掉 `Event` 后缀）；`argsType` 取泛型实参；与同名 CLR 事件合并为一项，`kind=routed`，`id` 取 CLR 事件 `E:` ID（存在时）否则字段 ID。
  - CLR 事件：仅源码类型中未与路由事件合并的 `public event`，`kind=clr`，`argsType` 取 `EventHandler<T>` 的 `T`，非泛型 `EventHandler` 为 `System.EventArgs`。
  - `cancelable`：`argsType` 派生自 `System.ComponentModel.CancelEventArgs`。
  - 方法：仅源码类型中的 `public` 普通方法（`MethodKind.Ordinary`），排除 `override`、`[AgentIgnore]`；`static` 标志；`signature` 用 `SymbolDisplayFormat`：返回类型、名称、类型参数、参数（类型与名称、默认值）、约束，类型用最短限定名。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void RoutedEventMergesWithClrWrapper()
{
    var e = Event(Fixture.Events, "FakeTag", "Closed");           // ClosedEvent = RoutedEvent.Register<FakeTag, RoutedEventArgs>(nameof(Closed), Bubble) + add/remove
    (e.Kind, e.ArgsType, e.Id).ShouldBe(("routed", "Avalonia.Interactivity.RoutedEventArgs", "E:Fixture.FakeTag.Closed"));
    Component(Fixture.Events, "FakeTag").Events.Count(x => x.Name == "Closed").ShouldBe(1);
}

[Fact] public void InheritedAvaloniaRoutedEventsAndClrEvents()
{
    Event(Fixture.Events, "FakeButton", "Click").DeclaredBy.ShouldStartWith("T:Avalonia.Controls.Button@12.1.");
    var closing = Event(Fixture.Events, "FakeTabs", "TabClosing");  // public event EventHandler<FakeClosingEventArgs>?，Args : CancelEventArgs
    (closing.Kind, closing.Cancelable).ShouldBe(("clr", true));
}

[Fact] public void PublicMethodsWithSignatures()
{
    var m = Method(Fixture.Events, "FakeDialog", "ShowAsync");      // public static Task<bool> ShowAsync<TView>(string title, bool modal = true) where TView : Control, new()
    m.Static.ShouldBeTrue();
    m.Signature.ShouldBe("Task<bool> ShowAsync<TView>(string title, bool modal = true) where TView : Control, new()");
    Component(Fixture.Events, "FakeDialog").Methods.ShouldNotContain(x => x.Name == "OnApplyTemplate");
}
```

- [ ] **Step 2: 跑测试确认失败**。 - [ ] **Step 3: 实现**。 - [ ] **Step 4: 跑全量测试确认绿**。

---

### Task 7: 枚举、数据类型、数据契约、伪类、模板部件

（实现 K20 K21 K23；模板部件按 K27 标注 internal-observable）

**Files:**
- Create: `src/AtomUI.Tools.Agent.SourceGeneration/Contributors/EnumContributor.cs`、`DataTypeContributor.cs`、`ItemDataContributor.cs`、`PseudoClassContributor.cs`、`TemplatePartContributor.cs`
- Test: `tests/AtomUI.Tools.Agent.SourceGeneration.Tests/TypeKnowledgeTests.cs`

**Interfaces:**
- Consumes: Task 4–6 产出的组件与成员。
- 规则：
  - `enums`：组件属性类型、方法参数类型、数据类型属性类型中出现的枚举（拆 `Nullable<>`），含外部程序集枚举；`flags` = 有 `[Flags]`；成员按声明顺序，`value` 为常量值；按 `id` 排序。
  - `dataTypes`：本程序集带 `[AgentDataType]` 的类型；`kind` 为 `class`/`record`（`IsRecord`）/`interface`；`properties` 为其 `public` 实例属性（`kind=clr`）；`implements` 为其实现接口中同样带 `[AgentDataType]` 的接口 ID。
  - `itemData`：组件上每个 `[AgentItemData]` → `itemsProperty` 为组件上该名称属性的 ID（找不到写 `P:<组件>.<名称>`），`dataType` 为类型 ID，`implementations` 为本程序集实现该接口（或即该类）且带 `[AgentDataType]` 的类型 ID，排序。
  - `pseudoClasses`：组件及基类链上 `[PseudoClasses]` 的值，去重后按名称排序；`summary` 取实参引用的常量字段的 `<summary>`（实参为字面量时无）。
  - `templateParts`：组件及基类链上 `[TemplatePart(name, type)]`，`stability` 固定 `internal-observable`，按名称排序。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void EnumsIncludeNullableAndFlags()
{
    var facts = Run(Fixture.Types);
    var e = facts.Enums.Single(x => x.Name == "FakeColor");        // 属性类型 FakeColor?
    e.Members.Select(m => (m.Name, m.Value)).ShouldBe([("Default", 0L), ("Primary", 1L)]);
    e.Members[1].Summary.ShouldBe("Primary color.");
    facts.Enums.Single(x => x.Name == "FakeButtons").Flags.ShouldBeTrue();
}

[Fact] public void ItemDataLinksControlToDataContracts()
{
    var tabs = Component(Fixture.Types, "FakeTabs");                // [AgentItemData(typeof(IFakeTabData))]，FakeTabData : IFakeTabData 带 [AgentDataType]
    var link = tabs.ItemData.Single();
    link.ItemsProperty.ShouldBe("P:Avalonia.Controls.ItemsControl.ItemsSource");
    link.Implementations.ShouldBe(["T:Fixture.FakeTabData"]);
    Run(Fixture.Types).DataTypes.Single(x => x.Name == "FakeTabData").Implements.ShouldBe(["T:Fixture.IFakeTabData"]);
}

[Fact] public void PseudoClassesAndTemplateParts()
{
    var c = Component(Fixture.Types, "FakeButton");                 // [PseudoClasses(FakePseudo.Loading, ":danger")]，FakePseudo.Loading 有 <summary>
    c.PseudoClasses.Select(p => p.Name).ShouldBe([":danger", ":loading"]);
    c.PseudoClasses.Single(p => p.Name == ":loading").Summary.ShouldBe("Loading state.");
    c.TemplateParts.Single().ShouldSatisfyAllConditions(t => t.Name.ShouldBe("PART_Icon"), t => t.Stability.ShouldBe("internal-observable"));
}
```

- [ ] **Step 2: 跑测试确认失败**。 - [ ] **Step 3: 实现**。 - [ ] **Step 4: 跑全量测试确认绿**。

---

### Task 8: Analyzer 规则 ATOMUIAGENT001–008

（保障 K9 K15 K21 K22 K23 K26 的可抽取性）

**Files:**
- Create: `src/AtomUI.Tools.Agent.SourceGeneration/Analyzers/AgentDiagnostics.cs`、`AgentDocumentationAnalyzer.cs`（001、002、007）、`AgentComponentAnalyzer.cs`（004、005、008）、`AgentPseudoClassAnalyzer.cs`（003）、`AgentObsoleteAnalyzer.cs`（006）
- Test: `tests/AtomUI.Tools.Agent.SourceGeneration.Tests/AnalyzerTests.cs`、`AnalyzerHarness.cs`

**Interfaces:**
- Consumes: Task 4 `WellKnownTypes`、Task 5 `ObsoleteParser` 的正则。
- Produces：`AgentDiagnostics` 中 8 个 `DiagnosticDescriptor`（ID、标题英文、`Category = "AtomUI.Tools.Agent"`、`DefaultSeverity = Warning`、`isEnabledByDefault: true`）；每个 Analyzer 在 `CompilationStartAction` 中读取 `build_property.AtomUIAgentKnowledge`，未启用则不注册任何后续动作；`AnalyzerHarness.Run(DiagnosticAnalyzer analyzer, string source, bool enabled = true) -> ImmutableArray<Diagnostic>`。
- 规则判定：
  - 001：`[AgentComponent]`/`[AgentDataType]` 源码类型中的 `public` 属性、事件、普通方法，以及没有 CLR 包装的 Avalonia 属性字段，`DocComments.Summary` 为 `null`。
  - 002：本程序集 `public` 枚举的成员无 `<summary>`。
  - 003：`[AgentComponent]` 类型中 `PseudoClasses.Set(x, …)`/`PseudoClasses.Add(x)` 的 `x` 为常量，但不在该类型及基类链的 `[PseudoClasses]` 中。
  - 004：`category` 不匹配 `^[a-z0-9]+(-[a-z0-9]+)*$`。
  - 005：`Kind == Control` 且派生自 `ItemsControl`，无 `[AgentItemData]`。
  - 006：`[Obsolete]` 消息不匹配两种弃用格式（无消息也报）。
  - 007：`public` 类型带 `[TypeConverter]`，`<remarks>` 中没有 `<example>`。
  - 008：`public`、非抽象、派生自 `Avalonia.Controls.Control` 的类，既无 `[AgentComponent]` 也无 `[AgentIgnore]`。

- [ ] **Step 1: 写失败测试**：每条规则一对用例——违规源码报且仅报该 ID 一次（断言 `Id` 与位置所在的标识符名），合规源码零诊断；外加 `DisabledAnalyzersReportNothing`：同一违规源码在 `enabled: false` 时零诊断。
- [ ] **Step 2: 跑测试确认失败**。 - [ ] **Step 3: 实现**。 - [ ] **Step 4: 跑全量测试确认绿**（含 `EnforceExtendedAnalyzerRules` 下 0 警告）。

---

### Task 9: 打包、文档同步与收尾验证

**Files:**
- Create: `src/AtomUI.Tools.Agent.SourceGeneration/buildTransitive/AtomUI.Tools.Agent.SourceGeneration.props`
- Modify: `src/AtomUI.Tools.Agent.SourceGeneration/AtomUI.Tools.Agent.SourceGeneration.csproj`（打包项）、`src/AtomUI.Tools.Agent.Annotations/*.csproj`、`src/AtomUI.Tools.Agent.Knowledge/*.csproj`（包元数据 Title/Description/Tags）
- Modify: `docs/tools/agent-knowledge/overview.md`、`docs/reference/agent-docs/code-conventions.md`（与实现对齐，见 Step 3）

**Interfaces:**
- buildTransitive props：`<CompilerVisibleProperty Include="AtomUIAgentKnowledge;AtomUIAgentKnowledgeGenerator;AtomUIAgentKnowledgeDependencyPrefixes;PackageId;Version" />`；`AtomUIAgentKnowledge` 为 `true` 时设置 `GenerateDocumentationFile=true`（保证 XML 注释被解析）。
- 包布局：`AtomUI.Tools.Agent.SourceGeneration.nupkg` 含 `analyzers/dotnet/cs/AtomUI.Tools.Agent.SourceGeneration.dll` 与 `analyzers/dotnet/cs/AtomUI.Tools.Agent.Knowledge.dll`（netstandard2.0）、`buildTransitive/AtomUI.Tools.Agent.SourceGeneration.props`，无 `lib/`；同时以 `lib/netstandard2.0/AtomUI.Tools.Agent.SourceGeneration.dll` 提供给 S4 产品层编译引用（产品层生成器需继承 `AgentKnowledgeGenerator`）。
- 可选产品 SG 的打包约束（已写入工具文档）：产品 SG 包同样把 `AtomUI.Tools.Agent.Knowledge.dll`、`AtomUI.Tools.Agent.SourceGeneration.dll` 放入自己的 `analyzers/dotnet/cs/`，并在其 buildTransitive props 中设置 `AtomUIAgentKnowledgeGenerator=<GeneratorId>`。

- [ ] **Step 1: 打包验证**

```bash
dotnet pack src/AtomUI.Tools.Agent.Annotations -c Release
dotnet pack src/AtomUI.Tools.Agent.Knowledge -c Release
dotnet pack src/AtomUI.Tools.Agent.SourceGeneration -c Release
unzip -l .artifacts/Nuget/Release/AtomUI.Tools.Agent.SourceGeneration.1.0.0.nupkg
```

Expected：三个包生成；Roslyn 包列表含上述 `analyzers/`、`buildTransitive/`、`lib/netstandard2.0/` 条目，不含 System.Text.Json。

- [ ] **Step 2: 消费方冒烟**：在 scratchpad 建一个引用 Avalonia 12.1.4 与本地三个包（`--add-source .artifacts/Nuget/Release`）的类库，含一个 `[AgentComponent("general")]` 控件；`dotnet build` 默认不生成 `AtomUIAgentKnowledge.g.cs`；`dotnet build -p:AtomUIAgentKnowledge=true -p:EmitCompilerGeneratedFiles=true` 生成该文件且常量 JSON 含该组件、缺 `<summary>` 时出现 `ATOMUIAGENT001` 警告。冒烟目录用后删除。
- [ ] **Step 3: 文档同步**（以正式文档为契约修代码，确属文档需细化才改文档）：
  - `docs/tools/agent-knowledge/overview.md` 已按「关闭时立即返回」「生成器选择」「自动开启 XML 文档」更新；若实现与之不符，改代码。补充一条：外部程序集只收 Avalonia 属性与路由事件，不收纯 CLR 成员（Task 5、6 的规则）。
  - 若 Task 3 证明条件 Attribute 必须定义符号才可见，则在工具文档「开关与性能」中补「开启时定义 `ATOMUI_AGENT_KNOWLEDGE`」，并在 buildTransitive props 中实现。
  - `docs/reference/agent-docs/code-conventions.md`：`ATOMUIAGENT008` 改为「`public`、非抽象、派生自 `Control` 的类……」。
- [ ] **Step 4: 全量验证**：`dotnet build AtomUI.Tools.slnx` 0 警告；三个测试项目全部 PASS；`git diff --check` 通过。
- [ ] **Step 5: 交付审查**：汇总改动、测试数量、打包清单与冒烟结果交用户；**不提交**。
