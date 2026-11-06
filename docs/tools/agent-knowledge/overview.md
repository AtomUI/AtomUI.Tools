# Agent 知识抽取工具

AtomUI.Tools 下的 `AtomUI.Tools.Agent.*` 基础包是 [AtomUI Agent 文档标准](../../reference/agent-docs/overview.md)
的**可执行实现**：标准规定 Agent 需要哪些知识（[知识模型](../../reference/agent-docs/knowledge-model.md) K1–K27）
以及它们的结构（[知识清单 schema](../../reference/agent-docs/knowledge-schema.md)），基础包把这些规定实现为
模型、导出声明特性、Source Generator 框架、抽取器、规范检查与导出工具。

AtomUI 生态的产品都建立在 Avalonia 与 AtomUI.Core 主题体系（Semantic Part、Design Token、ControlTheme）之上，
因此**这两部分的抽取都由基础包完成**。各产品默认只引用基础包，不需要编写任何 Source Generator；只有产品存在
AtomUI 公共体系之外的专属概念时，才基于基础包编写自己的 AI 知识 Source Generator。

## 分层

```text
AtomUI.Tools（发布到 NuGet，生态唯一实现）
 ├─ AtomUI.Tools.Agent.Knowledge           ① 知识模型：K1–K26 的结构化类型、schema 版本、确定性序列化与读取
 ├─ AtomUI.Tools.Agent.Annotations         ② 导出声明特性：产品在 Properties/LLMsExports.cs 集中声明组件、数据契约等无法推断的知识
 ├─ AtomUI.Tools.Agent.SourceGeneration    ③ SG 框架：生成器基类、抽取管线、扩展点、开关、输出通道
 │                                          ④ Avalonia 通用抽取器：K4 K5 K9 K15–K23 K26
 │                                          ⑤ AtomUI 主题体系抽取器：K24 Semantic Part、K25 Token（静态部分）、K16 主题来源默认值
 │                                          ⑥ 规范检查：ATOMUIAGENT001–012 Analyzer
 │                                          ⑦ 构建集成：buildTransitive props（开关、编译器可见属性、XML 文档、主题 AXAML）
 └─ AtomUI.Tools.Agent.Export              ⑧ 导出工具 atomui-agent-knowledge：导出知识清单、计算 K25 Token 数值、合并与检查成员说明译文（i18n sync / i18n check）

AtomUIV6（AtomUI.Core）
 └─ 提供公开的 Token 快照入口 TokenSnapshotExporter，供 ⑧ 计算 Token 数值

各产品仓库（AtomUIV6、AtomUI.Mobile、AtomUI.Charts、AtomUI.DockSystem、DataGrid …）
 └─ 默认只引用基础包；存在专属概念时编写本产品 SG（继承基础包，可选）
```

| 包 | 位置 | 目标框架 | 职责 |
| --- | --- | --- | --- |
| `AtomUI.Tools.Agent.Knowledge` | AtomUI.Tools | netstandard2.0；net10.0 | 知识模型、确定性 JSON 写出（无依赖）；net10.0 目标提供读取与 schema 版本校验，供 llms 生成器、AtomUI.Cli、MCP 使用 |
| `AtomUI.Tools.Agent.Annotations` | AtomUI.Tools | netstandard2.0 | 导出声明特性（`LLMsExport`、`LLMsExportDataTypes`、`LLMsExclude`，程序集级），全部 `[Conditional("ATOMUI_AGENT_KNOWLEDGE")]`；规范见 [LLMs 导出声明规范](../../reference/agent-docs/llms-exports.md) |
| `AtomUI.Tools.Agent.SourceGeneration` | AtomUI.Tools | netstandard2.0 | SG 框架、Avalonia 通用抽取器、AtomUI 主题体系抽取器、规范检查、构建集成；自带 `DefaultAgentKnowledgeGenerator` |
| `AtomUI.Tools.Agent.Export` | AtomUI.Tools | net10.0（dotnet tool `atomui-agent-knowledge`） | 构建后导出知识清单；调用 AtomUI.Core 的 Token 快照入口计算 Token 数值并合并；`i18n sync` / `i18n check` 维护[成员说明译文](../../reference/agent-docs/narrative-contract.md#成员说明译文) |

## AtomUI 主题体系的识别方式

基础包**不编译引用** AtomUI.Core，只按元数据名识别 AtomUI 的主题契约，与 AtomUI.Generator 的做法一致：

| 知识 | 识别依据 |
| --- | --- |
| K24 Semantic Part | `AtomUI.Theme.SemanticPartAttribute` 的全部命名参数；定制入口为生成的 `<Owner><Part>Style` 类型 |
| K25 Token（静态部分） | `[ControlDesignToken]` 类的公共属性（名称、类型、`<summary>`、`CalculateTokenValues` 中的赋值表达式）；`[GlobalDesignToken]` + `[DesignTokenKind]`；公开入口 `XxxTokenKind` |
| K16 主题来源默认值 | 组件 ControlTheme AXAML（经 `AdditionalFiles` 传入）中目标为该组件、针对该属性的 `Setter`，记录条件选择器与 `{atom:SharedTokenResource X}` / `{atom:XxxTokenResource X}` 引用 |

AtomUI.Core 的主题契约（Attribute 名称与参数、AXAML 标记扩展名称）发生变化时，基础包必须同步发布新版本；
基础包测试以模拟 AtomUI 契约的 fixture 锁定识别规则。

## 扩展点（产品 SG，可选）

```csharp
namespace AtomUI.Tools.Agent.SourceGeneration;

public abstract class AgentKnowledgeGenerator : IIncrementalGenerator
{
    protected abstract string GeneratorId { get; }
    protected virtual IReadOnlyList<IKnowledgeContributor> CreateContributors() => Array.Empty<IKnowledgeContributor>();
}

public interface IKnowledgeContributor
{
    string Id { get; }
    void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge);
}
```

- 基类先运行全部 Avalonia 通用抽取器与 AtomUI 主题体系抽取器，再按顺序运行产品贡献者。
- 产品贡献者在同一 `KnowledgeBuilder` 上追加知识，不能删除或改写基础抽取器产出的条目，只能写入知识模型已定义的字段。
- 产品贡献者读取非 C# 输入只通过 `AdditionalFiles`。
- 实现沿用 AtomUI.Generator 的做法：`ForAttributeWithMetadataName`，只缓存元数据名与值类型，不缓存 `ISymbol`。

## 职责边界

| 能力 | 基础包 | 产品 SG（可选） |
| --- | --- | --- |
| 知识模型、schema、序列化 | 唯一定义处 | 不得自定义格式或扩展字段 |
| 生成器管线、开关、输出通道、确定性 | 提供 | 只能继承 `AgentKnowledgeGenerator` |
| Avalonia 通用知识与 AtomUI 主题体系知识 | 一套算法 | 不得复制或改写 |
| Token 数值计算 | 导出工具 + AtomUI.Core 快照入口 | 不涉及 |
| 规范检查 | 提供 | 可增加产品专属规则（诊断前缀使用本产品前缀） |
| AtomUI 公共体系之外的专属概念 | 提供扩展点 | 只实现这一部分 |
| 读取、合并、校验 | 提供（供 llms 生成器与 AtomUI.Cli 使用） | 不涉及 |

模型需要新增字段时，修改基础包的知识模型并按 schema 版本规则发布，不允许产品 SG 私自扩展。

## 产品接入

```xml
<!-- 所有 AtomUI 生态产品的默认接入 -->
<PackageReference Include="AtomUI.Tools.Agent.Annotations" PrivateAssets="all" />
<PackageReference Include="AtomUI.Tools.Agent.SourceGeneration" PrivateAssets="all" />
```

- 主题 AXAML：buildTransitive props 在开关开启时把项目内 `**/Themes/**/*.axaml` 加入 `AdditionalFiles`。
- 引用文档：开关开启时，buildTransitive targets 在引用解析之后，把文件名以任一收集前缀开头的每个引用程序集
  （`@(ReferencePath)`）旁同名的 `.xml` 文档文件（存在时）加入 `AdditionalFiles`，并标记元数据
  `AtomUIAgentKnowledgeKind=ReferenceDocs`（经 `CompilerVisibleItemMetadata` 传给生成器与 Analyzer）。收集前缀取自
  MSBuild 属性 `AtomUIAgentKnowledgeDependencyPrefixes`（分号分隔，同时决定知识清单 `dependencies` 的收集范围）：
  属性为空时默认 `AtomUI.`，非空时以属性值为准；`Avalonia` 前缀始终包含，不受该属性影响。Roslyn 不为 Source
  Generator 提供元数据引用的文档，继承自 Avalonia 与 AtomUI 自有程序集的成员说明、指向外部成员的 `<inheritdoc/>`
  由此解析。产品设置 `AvaloniaAccessUnstablePrivateApis=true` 时，Avalonia 包先移除 ref 程序集，直到 `CoreCompile`
  之前才由 `AddReferencePathsToRealAvaloniaAssemblies` 把 `lib/` 下的实现程序集加回 `@(ReferencePath)`；引用文档目标在
  该模式下依赖这个目标，保证 Avalonia.Base、Avalonia.Controls 等核心程序集的文档同样被收集。
- 编写了产品 SG 的产品改为引用自己的 SG 包（其中已包含基础包程序集）。生成器选择由 MSBuild 属性
  `AtomUIAgentKnowledgeGenerator` 决定：为空或 `default` 时运行默认生成器；产品 SG 包在其 buildTransitive props
  中设置为自己的 `GeneratorId`，此时默认生成器不输出，避免重复。
- 产品 SG 包必须同时提供与基础包等价的 buildTransitive props/targets（导入或复制基础包的
  `AtomUI.Tools.Agent.SourceGeneration.props` / `.targets`）：`CompilerVisibleProperty` 列表、`AdditionalFiles` 的
  `AtomUIAgentKnowledgeKind` 元数据声明、`GenerateDocumentationFile`、`ReferenceDocs` 引用文档目标，再加上
  `AtomUIAgentKnowledgeGenerator=<GeneratorId>`。缺少这些时 `build_property.AtomUIAgentKnowledge` 到不了生成器，
  产品 SG 不会产出任何知识，也不报错。

## 打包

Roslyn 不会按 NuGet 依赖加载另一个分析器程序集。`AtomUI.Tools.Agent.SourceGeneration` 包把自身与
`AtomUI.Tools.Agent.Knowledge.dll` 一起放入 `analyzers/dotnet/cs/`，并在 `lib/netstandard2.0/` 提供程序集，
供产品 SG 项目继承基类时编译引用。该包不声明任何 NuGet 依赖，而基类 API 使用知识模型类型
（如 `KnowledgeBuilder.Document`），因此产品 SG 项目还须直接引用 `AtomUI.Tools.Agent.Knowledge`（`PrivateAssets="all"`）
作为编译引用。产品 SG 打包时同样把这两个程序集放入自己的 `analyzers/dotnet/cs/`，并按「产品接入」提供
buildTransitive props/targets。
不采用 source-only 分发：多份代码副本会让各产品的算法版本难以对齐。
知识清单的 `extractor` 字段记录基础算法程序集（`AtomUI.Tools.Agent.SourceGeneration`）的名称与版本，而不是继承它的
产品 SG：同一版本号即同一套抽取算法。

## 开关与性能

| 机制 | 规定 |
| --- | --- |
| 开关 | MSBuild 属性 `AtomUIAgentKnowledge`，默认 `false`，经 `CompilerVisibleProperty` 传给生成器与 Analyzer |
| 关闭时 | 生成器读取开关后立即返回，不做任何语义分析；Analyzer 不注册后续动作；不添加 AdditionalFiles；对编译时长无可测影响 |
| 开启时 | buildTransitive props 自动设置 `GenerateDocumentationFile=true`，保证 XML 注释被解析；加入 `ReferenceDocs` 引用文档（见「产品接入」） |
| 编译器可见项 | `CompilerVisibleProperty`：`AtomUIAgentKnowledge`、`AtomUIAgentKnowledgeGenerator`、`AtomUIAgentKnowledgeDependencyPrefixes`（分号分隔，默认 `AtomUI.`；生成器据此收集 `dependencies`，buildTransitive targets 也据此收集 `ReferenceDocs`，见「产品接入」）、`PackageId`、`Version`；`CompilerVisibleItemMetadata`：`AdditionalFiles` 的 `AtomUIAgentKnowledgeKind` |
| 开启场景 | 产品 CI 的 Agent 文档流水线与发布流水线；日常开发与普通发布构建不开启 |

## 产物通道

```text
编译（AtomUIAgentKnowledge=true）
  └─ 生成器产出 AtomUIAgentKnowledge.g.cs：internal static class 中的 const string（知识清单 JSON）
构建后（同一流水线）
  ├─ atomui-agent-knowledge export：以 MetadataLoadContext 只读加载程序集，取出该常量 → obj/agent-knowledge/<Assembly>.knowledge.json
  └─ atomui-agent-knowledge tokens：在独立进程中加载产品构建输出，调用 AtomUI.Core 的 Token 快照入口，把数值写入知识清单 values
```

- 开关关闭时不产出该常量，正式发布的程序集不含知识数据。
- `export` 只读取元数据、不执行产品代码；只有 `tokens` 执行产品代码，且在独立进程中运行。

### Token 快照入口契约

AtomUI.Core 提供公开静态方法（AtomUIV6 实现）：

```csharp
namespace AtomUI.Theme.DesignTokens;

public static class TokenSnapshotExporter
{
    // algorithms：default、dark、compact 的子集；controlAssemblies：声明控件 Token 的程序集
    public static string Export(IReadOnlyList<string> algorithms, IReadOnlyList<System.Reflection.Assembly> controlAssemblies);
}
```

返回 JSON：`{ "globalTokens": { "<token>": { "<algorithm>": "<value>" } }, "controlTokens": { "<identity>": { "<token>": { "<algorithm>": "<value>" } } } }`。
值使用 AtomUI 主题资源的不变文化字符串形式。`tokens` 命令按此契约调用，不依赖 AtomUI.Core 的 internal 类型。

## 消费方

- `atomui-llms-gen`：从配置声明的知识清单目录读取 `*.knowledge.json`，与叙述文档合并生成页面。
- AtomUI.Cli / MCP：读取同一知识清单，取代现有基于正则的源码分析管线，并提供用法校验。

## 维护不变量

- 知识模型、Avalonia 通用抽取与 AtomUI 主题体系抽取只存在于 AtomUI.Tools 的基础包；产品 SG 不得复制或改写。
- 知识清单只描述 `LLMsExport` 导出的组件、导出的数据类型及其 `public`、未被 `LLMsExclude` 排除的成员；不包含 K27 所列的内部实现。
- 沿基类链继承自外部程序集（如 Avalonia）的成员只收 Avalonia 属性与路由事件，不收纯 CLR 成员（见[代码侧约定](../../reference/agent-docs/code-conventions.md)）。
- 生成器不访问网络，不读取 `AdditionalFiles` 之外的文件。
- 同一源码与参数产出逐字节相同的知识清单。
