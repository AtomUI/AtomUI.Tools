# S2.1 导出声明重构实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把 S2 的类型级标注与自由字符串分类（`[AgentComponent]`、`[AgentItemData]`、`[AgentDataType]`、`[AgentIgnore]`）替换为程序集级集中声明（`LLMsExport`、`LLMsExportDataTypes`、`LLMsExclude`，写在 `Properties/LLMsExports.cs`；分类为生态统一枚举 `LLMsCategory`，可选产品内 `Group`），使抽取器与 Analyzer 完全符合 [LLMs 导出声明规范](../../reference/agent-docs/llms-exports.md)。

**Architecture:** 新增唯一的读取层 `Symbols/ExportDeclarations`：每次执行从 `compilation.Assembly` 的程序集特性解析出导出组件、数据类型（显式 + 自动）、排除类型与排除成员名，并收集声明错误。所有贡献者、`NearestWins` 与 Analyzer 改为向它查询，不再读取类型/成员上的特性。知识清单 schema、生成器宿主、XmlDocIndex、打包均不变。

**Tech Stack:** 同 S2（C#、netstandard2.0 Roslyn 组件、Roslyn 5.0.0、xunit.v3 + Shouldly、Avalonia 12.1.4 测试引用）。测试命令：`dotnet test tests/<Project>/<Project>.csproj --framework net10.0`。

**Spec:** `docs/superpowers/specs/2026-10-31-atomui-agent-docs-standard-design.md`（S2.1 行）；正式契约（实现必须逐条符合）：`docs/reference/agent-docs/llms-exports.md`、`code-conventions.md`、`knowledge-schema.md`、`docs/tools/agent-knowledge/overview.md`。

## Global Constraints

- **禁止任何写 git 的操作**（commit、add、stash、reset、checkout、restore、clean）；全部任务完成后统一交用户审查。每个任务以「构建 0 警告 + 全部测试绿」收尾。
- 新特性：命名空间 `AtomUI.Tools.Agent`；`[Conditional("ATOMUI_AGENT_KNOWLEDGE")]`；`[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]`；签名逐字按 `llms-exports.md`「声明特性」。旧的 4 个特性与 `AgentComponentKind` 在 Task 1–3 期间与新特性**共存**（保证每个任务收尾全绿），在 Task 4 末尾**删除**，不保留兼容层（包未发布）。
- 知识清单输出格式不变：`components[].kind` 仍为 `control`/`item`/`service`/`helper`；`itemData[]`、`dataTypes[]` 字段不变。
- 约定排除命名空间：类型的命名空间以 `.Primitives` 或 `.Internal` 结尾，或包含 `.Primitives.`、`.Internal.`（序数比较）。只影响 `ATOMUIAGENT008`。
- 声明文件判定：语法树 `FilePath` 规范化为 `/` 分隔后，以 `/Properties/LLMsExports.cs` 结尾（文件名部分忽略大小写）；没有路径的语法树（测试内存树）视为不符合。
- 成员排除匹配：组件 C 的排除名集合 = C 及其基类链上所有本程序集类型的 `LLMsExclude(typeof(T), name)` 之并集；C 链上任一成员的逻辑名（属性名、Avalonia 属性字段名或其去掉 `Property` 后缀的名称、事件名、路由事件字段名或其去掉 `Event` 后缀的名称、方法名、枚举成员名）在集合中即不导出，且占用该名称（沿用 `NearestWins` 的保留语义）。
- 自动导出数据类型：本程序集内声明的 `ItemData` 类型（接口、类、record）+ 本程序集内实现/派生自任一 `ItemData` 类型（无论其所在程序集）的 `public` 非抽象类与 record；`LLMsExclude(typeof(T))` 可排除自动导出项。
- 诊断描述符：保留 001–008 的 ID 与严重性，按契约更新标题；新增 009–012（Warning、Category `AtomUI.Tools.Agent`、默认启用），登记到 `AnalyzerReleases.Unshipped.md`。
- 确定性：同一类型被多次导出时（011 情形），生成器只输出一项，取 `LLMsCategory` 枚举值最小、其次 `Group` 序数最小者；所有集合按序数排序。
- 分类：`LLMsCategory` 枚举（11 个，顺序与输出 ID 逐字按 `llms-exports.md`「分类」表）；知识清单 `category` 写输出 ID（`data-entry` 等），`group` 设置时写出。分类标题与顺序由标准内置，不读配置。
- 代码风格与 S2 一致；复用 `TypeChain`、`SymbolIds.TryOf`、`ComponentContributor.IsPublicApi`、`DocComments`，不复制逻辑。

## Review Focus

- `LLMsExclude(typeof(Button), nameof(Button.IsUsedInCompactSpace))` 指向**没有 CLR 包装、只有 Avalonia 属性字段**的属性时，按字段名或去后缀名均能命中 → Task 3 测试 `ExcludeMatchesAvaloniaFieldWithoutWrapper`。
- `ItemData` 类型位于被引用程序集（如 AtomUI.Controls 的 `ISelectOption`），实现类在本程序集 → `itemData` 正确解析，实现类自动导出 → Task 3 测试 `ItemDataFromReferencedAssemblyAutoExportsLocalImplementations`。
- `LLMsExport(typeof(Generic<>))` 开放泛型 → 按 `OriginalDefinition` 匹配源类型，不崩溃 → Task 2 测试 `OpenGenericExportResolves`。
- 同一类型被导出两次（类别不同、声明顺序不同）→ 生成器输出唯一一项且与声明顺序无关；Analyzer 报 011 → Task 2 测试 `DuplicateExportIsDeterministic`、Task 4 测试 `Rule011ReportsDuplicateExport`。
- 声明文件路径为 Windows 分隔符或文件名大小写不同（`properties\LLMsExports.CS`）→ 仍视为合规，不报 009 → Task 4 测试 `Rule009AcceptsPlatformPathVariants`。

---

### Task 1: 新导出声明特性

**Files:**
- Create: `src/AtomUI.Tools.Agent.Annotations/{LLMsExportAttribute,LLMsExportKind,LLMsCategory,LLMsExportDataTypesAttribute,LLMsExcludeAttribute}.cs`
- Modify: `src/AtomUI.Tools.Agent.Annotations/AtomUI.Tools.Agent.Annotations.csproj`（Description 改写为新特性名）
- Test: `tests/AtomUI.Tools.Agent.Knowledge.Tests/AnnotationsTests.cs`（新增用例；旧特性用例保留到 Task 4）

**Interfaces:**
- Produces（`AtomUI.Tools.Agent`）：
  - `LLMsExportAttribute(Type type, LLMsCategory category)`：`Type Type {get;}`、`LLMsCategory Category {get;}`、`string? Group {get;set;}`、`LLMsExportKind Kind {get;set;} = Control`、`Type[] ItemData {get;set;} = Array.Empty<Type>()`、`string ItemsProperty {get;set;} = "ItemsSource"`
  - `enum LLMsExportKind { Control, Item, Service, Helper }`
  - `enum LLMsCategory { General, Layout, Navigation, DataEntry, DataDisplay, Feedback, Window, Visualization, Code, AI, Other }`
  - `LLMsExportDataTypesAttribute(params Type[] types)`：`Type[] Types {get;}`
  - `LLMsExcludeAttribute(Type type)`、`LLMsExcludeAttribute(Type type, string member)`：`Type Type {get;}`、`string? Member {get;}`

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void ExportAttributesAreAssemblyLevelConditionalAndMultiple()
{
    foreach (var t in new[] { typeof(LLMsExportAttribute), typeof(LLMsExportDataTypesAttribute), typeof(LLMsExcludeAttribute) })
    {
        t.GetCustomAttribute<ConditionalAttribute>()!.ConditionString.ShouldBe("ATOMUI_AGENT_KNOWLEDGE");
        var usage = t.GetCustomAttribute<AttributeUsageAttribute>()!;
        (usage.ValidOn, usage.AllowMultiple).ShouldBe((AttributeTargets.Assembly, true));
    }
    var e = new LLMsExportAttribute(typeof(object), LLMsCategory.General);
    (e.Kind, e.ItemsProperty, e.ItemData.Length, e.Group).ShouldBe((LLMsExportKind.Control, "ItemsSource", 0, (string?)null));
    new LLMsExcludeAttribute(typeof(object)).Member.ShouldBeNull();
    new LLMsExcludeAttribute(typeof(object), "X").Member.ShouldBe("X");
    typeof(LLMsExportKind).GetEnumNames().ShouldBe(["Control", "Item", "Service", "Helper"]);
    typeof(LLMsCategory).GetEnumNames().ShouldBe(["General", "Layout", "Navigation", "DataEntry", "DataDisplay", "Feedback", "Window", "Visualization", "Code", "AI", "Other"]);
}
```

- [ ] **Step 2: 跑测试确认失败**（编译失败）。
- [ ] **Step 3: 实现** 新特性（旧特性暂不动）；`WellKnownTypes` 新增 `LLMsExportAttribute`、`LLMsExportDataTypesAttribute`、`LLMsExcludeAttribute` 三个元数据名解析，旧成员保留。
- [ ] **Step 4: 验证** `dotnet build AtomUI.Tools.slnx` 0 警告；三个测试项目全绿。

---

### Task 2: ExportDeclarations 读取层

**Files:**
- Create: `src/AtomUI.Tools.Agent.SourceGeneration/Symbols/ExportDeclarations.cs`
- Modify: `src/AtomUI.Tools.Agent.SourceGeneration/KnowledgeContext.cs`（暴露 `ExportDeclarations Exports`，按执行惰性构建一次）
- Test: `tests/AtomUI.Tools.Agent.SourceGeneration.Tests/ExportDeclarationsTests.cs`、`Fixtures/ExportFixtures.cs`

**Interfaces:**
- Produces（`internal`，命名空间 `AtomUI.Tools.Agent.SourceGeneration.Symbols`）：

```csharp
internal sealed class ExportDeclarations
{
    public static ExportDeclarations Read(Compilation compilation, WellKnownTypes types, CancellationToken token);

    public IReadOnlyList<ComponentExport> Components { get; }            // 每类型唯一，按类型 doc ID 排序
    public ComponentExport? FindComponent(INamedTypeSymbol type);         // 比较 OriginalDefinition
    public bool IsDataType(INamedTypeSymbol type);                        // 显式 + 自动，减去整体排除
    public IReadOnlyList<INamedTypeSymbol> DataTypes { get; }             // 按 doc ID 排序
    public bool IsTypeExcluded(INamedTypeSymbol type);                    // LLMsExclude(typeof(T))
    public ISet<string> ExcludedMemberNames(INamedTypeSymbol type);       // type 及其基类链上本程序集类型的排除名并集
    public static bool IsConventionExcluded(INamedTypeSymbol type);       // .Primitives / .Internal
    public static bool IsDeclarationFile(SyntaxTree? tree);               // Properties/LLMsExports.cs 判定
    public IReadOnlyList<DeclarationProblem> Problems { get; }            // 009–012 的原始问题，供 Analyzer 报告
}

internal sealed class ComponentExport
{
    public INamedTypeSymbol Type { get; }
    public string Category { get; }                   // 输出 ID：general、layout、…、data-entry、ai、other
    public int CategoryOrder { get; }                 // LLMsCategory 枚举序号，用于排序
    public string? Group { get; }
    public string Kind { get; }                       // "control" | "item" | "service" | "helper"
    public IReadOnlyList<ITypeSymbol> ItemData { get; }
    public string ItemsProperty { get; }
    public Location? Location { get; }                // 特性的源位置
}

internal sealed class DeclarationProblem
{
    public string DiagnosticId { get; }               // "ATOMUIAGENT004"、"ATOMUIAGENT009".."012"
    public Location Location { get; }
    public string MessageArgument { get; }
}
```

- 规则：只读取 `compilation.Assembly.GetAttributes()`；`typeof` 参数取 `TypedConstant.Value as ITypeSymbol`，开放泛型用其 `OriginalDefinition`；`Group` 非 kebab-case 或同一分组 ID 出现在多个分类 → 记 004（组件仍导出，`group` 照写）；目标不是 `public` API 或不在本程序集 → 不纳入 `Components`/`DataTypes`/排除，记 010；重复导出 → 取 `category` 序数最小者纳入、其余记 011；类型同时被导出与整体排除 → 不导出、记 011；`ItemsProperty` 在组件基类链上找不到同名公共属性或 `<name>Property` 字段 → 记 012（组件仍导出，`itemsProperty` 回退为 `P:<组件>.<名称>`）；`LLMsExclude` 成员名在目标类型链上找不到任何公共成员逻辑名 → 记 012；特性所在语法树非声明文件 → 记 009（声明仍生效）。

- [ ] **Step 1: 写失败测试**

```csharp
[Fact] public void ReadsComponentsDataTypesAndExclusions()
{
    var d = Read(Fixture.Exports);   // Properties/LLMsExports.cs：Export(FakeButton,General)、Export(FakeTabs,Navigation,ItemData=[IFakeTabData])、
                                     // Export(FakeTabItem,Navigation,Kind=Item)、Export(FakePie,Visualization,Group="statistical")、DataTypes(FakeOptions)、Exclude(FakeInternalPanel)、Exclude(FakeButton,"Legacy")
    d.Components.Select(c => (c.Type.Name, c.Category, c.Kind, c.Group)).ShouldBe([("FakeButton","general","control",null), ("FakePie","visualization","control","statistical"), ("FakeTabItem","navigation","item",null), ("FakeTabs","navigation","control",null)]);
    d.DataTypes.Select(t => t.Name).ShouldBe(["FakeOptions", "FakeTabData", "IFakeTabData"]);   // FakeTabData 实现 IFakeTabData，自动导出
    d.IsTypeExcluded(Type("FakeInternalPanel")).ShouldBeTrue();
    d.ExcludedMemberNames(Type("FakeDerivedButton")).ShouldContain("Legacy");                  // 派生自 FakeButton
    d.Problems.ShouldBeEmpty();
}
[Fact] public void ConditionalAssemblyAttributesAreVisibleWithoutSymbol()   // 不定义 ATOMUI_AGENT_KNOWLEDGE
[Fact] public void ConventionExcludedNamespaces()                            // X.Primitives、X.Internal、X.Primitives.Y → true；X.PrimitivesFoo → false
[Fact] public void DeclarationFileDetection()                                // "/a/Properties/LLMsExports.cs"、"C:\\a\\properties\\LLMsExports.CS" → true；"/a/LLMsExports.cs"、"" → false
[Fact] public void CategoryIdsFollowContract()                               // 11 个枚举值 → 输出 ID 逐字对照 llms-exports.md（DataEntry→"data-entry"、AI→"ai" 等）
[Fact] public void OpenGenericExportResolves()                               // Review Focus：Export(typeof(FakeSource<>),DataDisplay)
[Fact] public void DuplicateExportIsDeterministic()                          // Review Focus：两条声明交换顺序 → Components 相同、取枚举值最小者；Problems 含 011
[Fact] public void ProblemsForInvalidDeclarations()                          // Group 非 kebab-case(004)、同一 Group 跨分类(004)、外部程序集类型(010)、internal 类型(010)、ItemsProperty 不存在(012)、排除成员不存在(012)、非声明文件(009)、导出且排除(011)
```

- [ ] **Step 2: 跑测试确认失败**。 - [ ] **Step 3: 实现**。 - [ ] **Step 4: 构建 0 警告；三个测试项目全绿**。

---

### Task 3: 抽取器迁移

**Files:**
- Modify: `Contributors/{ComponentContributor,ItemDataContributor,DataTypeContributor,EnumContributor,PropertyContributor,EventContributor,MethodContributor}.cs`、`Symbols/NearestWins.cs`
- Modify: `tests/AtomUI.Tools.Agent.SourceGeneration.Tests/Fixtures/{Component,Property,Event,Type}Fixtures.cs`、`ConsistencyKnowledgeTests.cs`、`ComponentKnowledgeTests.cs`、`GeneratorHostTests.cs`、`GeneratorHarness.cs`（fixture 改为每组附带一个 `Properties/LLMsExports.cs` 源文件）
- Test: 既有知识测试全部迁移；新增 `ExportKnowledgeTests.cs`

**Interfaces:**
- Consumes: Task 2 `KnowledgeContext.Exports`（`ExportDeclarations`）。
- 规则映射：
  - 组件集合 = `Exports.Components`（`kind`、`category` 输出 ID、`group` 取自声明）；`IsPublicApi` 校验已在读取层完成。
  - `itemData[]` = 组件声明的 `ItemData` × `ItemsProperty`；`implementations` = `Exports.DataTypes` 中是/实现/派生自该类型者，排序。
  - `dataTypes[]` = `Exports.DataTypes`。
  - 枚举：被 `Exports.IsTypeExcluded` 的枚举不收集；枚举成员按 `ExcludedMemberNames(enumType)` 排除。
  - 属性、事件、方法：原「成员带 `[AgentIgnore]`」判断改为「逻辑名 ∈ `ExcludedMemberNames(component)`」，保留名称占用语义（`NearestWins` 的 ignored keys 来自排除名集合）。
- 行为等价要求：除标注形式外，S2 已有测试的期望值不变（迁移后同一语义的 fixture 产出同样的知识）。

- [ ] **Step 1: 迁移 fixture 与既有测试，并写新增失败测试**

```csharp
[Fact] public void ExcludeMatchesAvaloniaFieldWithoutWrapper()                         // Review Focus
    => Component(Fixture.Exclusions, "FakeButton").Properties.ShouldNotContain(p => p.Name == "IsUsedInCompactSpace");
       // 只有 public static readonly StyledProperty<bool> IsUsedInCompactSpaceProperty；Exclude(FakeButton, "IsUsedInCompactSpace")
[Fact] public void ItemDataFromReferencedAssemblyAutoExportsLocalImplementations()     // Review Focus
{
    // 第二个编译单元作为元数据引用提供 IOtherOption；本程序集 FakeOption : IOtherOption；Export(FakeSelect,DataEntry,ItemData=[IOtherOption],ItemsProperty="OptionsSource")
    var c = Component(Fixture.CrossAssembly, "FakeSelect");
    c.ItemData.Single().ShouldSatisfyAllConditions(i => i.DataType.ShouldStartWith("T:Other.IOtherOption@"), i => i.Implementations.ShouldBe(["T:Fixture.FakeOption"]));
    Knowledge(Fixture.CrossAssembly).DataTypes.Select(d => d.Name).ShouldBe(["FakeOption"]);   // 外部接口不在本程序集 dataTypes
}
[Fact] public void UnexportedPublicControlIsNotEmitted()                               // public 控件未声明 → 不在 components
[Fact] public void AutoExportedDataTypeCanBeExcluded()                                 // Exclude(typeof(FakeTabData)) → 不在 dataTypes，也不在 implementations
```

- [ ] **Step 2: 跑测试确认新增用例失败、迁移用例的失败原因是旧实现**。
- [ ] **Step 3: 实现**。
- [ ] **Step 4: 构建 0 警告；三个测试项目全绿**（Analyzer 仍读旧特性，其测试使用自带源码，不受影响）。

---

### Task 4: Analyzer 迁移与 009–012

**Files:**
- Modify: `Analyzers/{AgentDiagnostics,AgentComponentAnalyzer,AgentDocumentationAnalyzer,AgentPseudoClassAnalyzer,AgentObsoleteAnalyzer}.cs`、`AnalyzerReleases.Unshipped.md`
- Create: `Analyzers/AgentExportDeclarationAnalyzer.cs`（009–012）
- Delete（本任务末尾）: `src/AtomUI.Tools.Agent.Annotations/{AgentComponentAttribute,AgentComponentKind,AgentItemDataAttribute,AgentDataTypeAttribute,AgentIgnoreAttribute}.cs`；`WellKnownTypes` 中的旧成员；`AnnotationsTests` 中的旧特性用例
- Modify: `tests/AtomUI.Tools.Agent.SourceGeneration.Tests/{AnalyzerTests,AnalyzerHarness}.cs`（`AnalyzerHarness.Run` 支持多文件、带路径的源；声明文件路径 `Properties/LLMsExports.cs`）

**Interfaces:**
- Consumes: `ExportDeclarations.Read`（在 `CompilationStartAction` 中构建一次）、`IsConventionExcluded`、`IsDeclarationFile`、`Problems`。
- 规则映射（契约 `llms-exports.md`「规则与诊断」+ `code-conventions.md`「Analyzer 规则」）：
  - 001：导出组件（含源码基类链）与 `Exports.DataTypes` 的公共成员，排除名集合中的成员跳过。
  - 002：本程序集 `public` 枚举，排除被 `IsTypeExcluded` 的枚举与排除名集合中的成员。
  - 003：仅导出组件。
  - 004：报告 `Exports.Problems` 中的 004（`Group` 非 kebab-case，或同一分组跨分类），位置为该 `Group` 实参。
  - 005：导出且 `Kind = Control`、派生自 `ItemsControl`、`ItemData` 为空，位置为该 `LLMsExport` 特性。
  - 006：维持现状（public API 过滤）。
  - 007：维持现状。
  - 008：`public` 非抽象 `Control` 派生类，未导出、未整体排除、非约定排除命名空间；位置为类型标识符。
  - 009–012：报告 `Exports.Problems`，ID、位置、参数取自 `DeclarationProblem`。
- 描述符标题（英文）按契约语义更新；004 "LLMs export group is not kebab-case or spans categories"；009 "LLMs export declaration outside Properties/LLMsExports.cs"、010 "LLMs export target is not a public type of this assembly"、011 "Type exported more than once or both exported and excluded"、012 "LLMs export references a member that does not exist"。

- [ ] **Step 1: 迁移既有 Analyzer 测试并写新增失败测试**：009–012 各一对违规/合规用例；`DisabledAnalyzersReportNothing` 覆盖新 Analyzer；以及

```csharp
[Fact] public void Rule009AcceptsPlatformPathVariants()        // Review Focus：路径 "C:\\src\\Lib\\properties\\LLMsExports.CS" → 无 009
[Fact] public void Rule011ReportsDuplicateExport()             // Review Focus：同一类型两条 LLMsExport → 恰一个 011，位置在第二条（按源位置排序后的非选中者）
[Fact] public void Rule008SkipsConventionNamespaces()          // Fixture.Lib.Primitives 下的 public 控件 → 无 008
```

- [ ] **Step 2: 跑测试确认失败**。 - [ ] **Step 3: 实现**，然后删除旧特性与其残留引用。 - [ ] **Step 4: 构建 0 警告（含 EnforceExtendedAnalyzerRules、RS2008）；三个测试项目全部绿；`grep -rn 'AgentComponent\|AgentItemData\|AgentDataType\|AgentIgnore' src tests` 无结果**。

---

### Task 5: 文档同步与收尾验证

**Files:**
- Modify（仅当实现与契约有出入时）：`docs/reference/agent-docs/llms-exports.md`、`code-conventions.md`、`docs/tools/agent-knowledge/overview.md`
- Modify: `docs/superpowers/specs/2026-10-31-atomui-agent-docs-standard-design.md`（S2.1 行标注「已实施」）

- [ ] **Step 1: 契约逐条核对**：`llms-exports.md` 的特性签名、自动导出规则、约定排除、诊断 004/005/008–012 文本与实现一致；不一致时改代码，确属契约需要细化才改文档并在报告列出。
- [ ] **Step 2: 打包与冒烟**：`dotnet pack` 三个包；在 scratchpad 建消费方类库（隔离 `NUGET_PACKAGES`），控件源码不加任何标注，`Properties/LLMsExports.cs` 声明一个组件与一个排除成员；默认构建无生成物、无诊断；`-p:AtomUIAgentKnowledge=true -p:EmitCompilerGeneratedFiles=true` 生成知识清单含该组件、不含被排除成员；把一条 `LLMsExport` 挪到其他文件出现 009。冒烟目录用后删除。
- [ ] **Step 3: 全量验证**：构建 0 警告、三个测试项目全绿、`git diff --check` 通过；`grep -rn 'AgentComponent\|AgentItemData\|AgentDataType\|AgentIgnore' src tests docs/reference docs/tools` 无结果。
- [ ] **Step 4: 交付审查**：汇总改动、测试数量与冒烟结果；**不提交**。
