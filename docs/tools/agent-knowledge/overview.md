# Agent 知识抽取工具

AtomUI.Tools 下的 `AtomUI.Tools.Agent.*` 基础包是 [AtomUI Agent 文档标准](../../reference/agent-docs/overview.md)
的**可执行实现**：标准规定 Agent 需要哪些知识（[知识模型](../../reference/agent-docs/knowledge-model.md) K1–K28）
以及它们的结构（[知识清单 schema](../../reference/agent-docs/knowledge-schema.md)），基础包把这些规定实现为
模型、导出声明特性、Source Generator 框架、抽取器、规范检查与导出工具。

AtomUI 生态的产品都建立在 Avalonia 与主题体系（Semantic Part、Design Token、ControlTheme）之上，因此**这两部分的
抽取都由基础包完成**。基础包不内置任何生态项目的类型名：Avalonia 是平台，直接识别；主题体系按
[主题知识契约](../../reference/agent-docs/theme-contract.md)由定义方声明角色映射后识别。各产品默认只引用基础包，不需要
编写任何 Source Generator；只有产品存在本标准之外的专属概念时，才基于基础包编写自己的 AI 知识 Source Generator。

## 分层

```text
AtomUI.Tools（发布到 NuGet，生态唯一实现）
 ├─ AtomUI.Tools.Agent.Knowledge           ① 知识模型：K1–K26 的结构化类型、schema 版本、确定性序列化与读取
 ├─ AtomUI.Tools.Agent.Annotations         ② 导出声明特性：产品在 Properties/LLMsExports.cs 集中声明组件、数据契约等无法推断的知识
 ├─ AtomUI.Tools.Agent.SourceGeneration    ③ SG 框架：生成器基类、抽取管线、扩展点、开关、输出通道
 │                                          ④ Avalonia 通用抽取器：K4 K5 K9 K15–K23 K26
 │                                          ⑤ 主题体系抽取器（按主题知识契约）：K24 Semantic Part、K25 Token（静态部分）、K16 主题来源默认值
 │                                          ⑥ 规范检查：ATOMUIAGENT001–016 Analyzer
 │                                          ⑦ 构建集成：buildTransitive props（开关、编译器可见属性、XML 文档、主题 AXAML）
 └─ AtomUI.Tools.Agent.Docs                ⑧ 工具 atomui-agent-docs：导出知识清单、调用 Token 快照入口计算 K25 数值、合并与检查成员说明译文（i18n sync / i18n check）

定义主题体系的产品（如 AtomUI.Core）
 └─ 按主题知识契约声明角色映射与 Token 快照入口，供 ⑤ 识别、⑧ 计算 Token 数值

各产品仓库（AtomUI、AtomUI.Mobile、AtomUI.Charts、AtomUI.DockSystem、DataGrid …）
 └─ 默认只引用基础包；存在专属概念时编写本产品 SG（继承基础包，可选）
```

| 包 | 位置 | 目标框架 | 职责 |
| --- | --- | --- | --- |
| `AtomUI.Tools.Agent.Knowledge` | AtomUI.Tools | netstandard2.0；net10.0 | 知识模型、确定性 JSON 写出（无依赖）；net10.0 目标提供知识清单与产品知识包的读取与 schema 版本校验（AOT 与裁剪兼容），供 `atomui-agent-docs`、AtomUI.Cli、MCP 使用 |
| `AtomUI.Tools.Agent.Annotations` | AtomUI.Tools | netstandard2.0 | 导出声明特性（`LLMsExport`、`LLMsExportDataTypes`、`LLMsExclude`，程序集级），全部 `[Conditional("ATOMUI_AGENT_KNOWLEDGE")]`；规范见 [LLMs 导出声明规范](../../reference/agent-docs/llms-exports.md) |
| `AtomUI.Tools.Agent.SourceGeneration` | AtomUI.Tools | netstandard2.0 | SG 框架、Avalonia 通用抽取器、主题体系抽取器（按主题知识契约）、规范检查、构建集成；自带 `DefaultAgentKnowledgeGenerator` |
| `AtomUI.Tools.Agent.Docs` | AtomUI.Tools | net10.0（dotnet tool `atomui-agent-docs`，由现有 `AtomUI.Tools.Agent.Export` 与 `AtomUI.Tools.LLMsGenerator` 合并） | 本文涉及的子命令：`export` 导出知识清单（诊断与后备，常规由 MSBuild 导出任务执行）；`tokens` 调用定义方声明的 Token 快照入口计算 Token 数值，写入 `token-values.json`；`i18n sync` / `i18n check` 维护[成员说明译文](../../reference/agent-docs/narrative-contract.md#成员说明译文) |

## 主题知识的识别方式

主题体系抽取器的识别规则、定义方的角色映射声明与 Token 快照入口全部由
[主题知识契约](../../reference/agent-docs/theme-contract.md)拥有，本文不复述。实现要点：

- 抽取器从当前编译及其引用程序集的 `AssemblyMetadataAttribute` 中读取 `AtomUIAgent.Theme.*` 映射；找不到映射时
  不产出 K24、K25 与主题来源默认值，也不报错（产品没有主题体系）。
- 基础包不编译引用任何生态项目，源码中不出现生态项目的类型名、命名空间或标记扩展名。
- 基础包测试用合成的主题体系 fixture（自带角色映射）锁定识别规则；定义方改动自己的类型时只需更新映射，基础包无需发布。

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

- 基类先运行全部 Avalonia 通用抽取器与主题体系抽取器，再按顺序运行产品贡献者。
- 产品贡献者在同一 `KnowledgeBuilder` 上追加知识，不能删除或改写基础抽取器产出的条目；产品专属概念只能写入
  `extensions`，并在同一份知识清单中写出对应的 `extensionDescriptors`（见[知识清单 schema](../../reference/agent-docs/knowledge-schema.md)）。
- 产品贡献者读取非 C# 输入只通过 `AdditionalFiles`。
- 实现沿用 AtomUI.Generator 的做法：`ForAttributeWithMetadataName`，只缓存元数据名与值类型，不缓存 `ISymbol`。

## 职责边界

| 能力 | 基础包 | 产品 SG（可选） |
| --- | --- | --- |
| 知识模型、schema、序列化 | 唯一定义处 | 不得自定义格式；专属概念只写入 `extensions` 并提供扩展描述 |
| 生成器管线、开关、输出通道、确定性 | 提供 | 只能继承 `AgentKnowledgeGenerator` |
| Avalonia 通用知识与主题体系知识 | 一套算法 | 不得复制或改写 |
| Token 数值计算 | 导出工具调用定义方声明的快照入口 | 不涉及 |
| 规范检查 | 提供 | 可增加产品专属规则（诊断前缀使用本产品前缀） |
| 本标准之外的专属概念 | 提供扩展点 | 只实现这一部分 |
| 读取、合并、校验 | 提供（供 `atomui-agent-docs` 与 AtomUI.Cli 使用） | 不涉及 |

生态通用的概念需要新增字段时，修改基础包的知识模型并按 schema 版本规则发布；产品专属概念走 `extensions`。需要专门
页面形态的概念必须进入知识模型（新增 K 编号），不得借扩展实现。

## 产品接入

```xml
<!-- 所有 AtomUI 生态产品的默认接入 -->
<PackageReference Include="AtomUI.Tools.Agent.Annotations" PrivateAssets="all" />
<PackageReference Include="AtomUI.Tools.Agent.SourceGeneration" PrivateAssets="all" />
```

- 主题 AXAML：buildTransitive props 在开关开启时把 MSBuild 属性 `AtomUIAgentKnowledgeThemeFiles` 匹配的 AXAML
  （默认 `**/Themes/**/*.axaml`，产品可覆盖）加入 `AdditionalFiles`。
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
  ├─ atomui-agent-docs export（或 MSBuild 导出任务）：以 MetadataLoadContext 只读加载程序集，取出该常量 → obj/agent-knowledge/<Assembly>.knowledge.json
  └─ atomui-agent-docs tokens：在独立进程中加载产品构建输出，调用定义方声明的 Token 快照入口，把数值写入 token-values.json
```

- 开关关闭时不产出该常量，正式发布的程序集不含知识数据。
- `export` 只读取元数据、不执行产品代码；只有 `tokens` 执行产品代码，且在独立进程中运行。

### Token 快照入口

入口的声明方式、方法签名与输出格式由[主题知识契约](../../reference/agent-docs/theme-contract.md#token-快照入口)拥有。
`tokens` 命令从产品程序集及其引用程序集的元数据中找到 `AtomUIAgent.Theme.TokenSnapshotProvider`，在独立进程中调用，
校验输出后写入 `token-values.json`；它不依赖任何生态项目的类型，也不解释取值组合的维度。

## 消费方

- `atomui-agent-docs`（合并阶段）：从知识汇集目录读取 `*.knowledge.json` 与 `token-values.json`，与叙述、示例、译文合并为产品知识包。
- AtomUI.Cli / MCP：读取合并后的产品知识包（不直接读知识清单），取代其原有基于正则的源码分析管线，并提供用法校验；见
  [Agent 文档工具链架构 · 与 AtomUI.Cli 的结合](../architecture.md)。

## 维护不变量

- 知识模型、Avalonia 通用抽取与主题体系抽取只存在于 AtomUI.Tools 的基础包；产品 SG 不得复制或改写。
- 基础包与导出工具不出现任何生态项目的类型名、命名空间或路径；生态项目的概念只经标准定义的声明获取。
- 知识清单只描述 `LLMsExport` 导出的组件、导出的数据类型及其 `public`、未被 `LLMsExclude` 排除的成员；不包含 K27 所列的内部实现。
- 沿基类链继承自外部程序集（如 Avalonia）的成员只收 Avalonia 属性与路由事件，不收纯 CLR 成员（见[代码侧约定](../../reference/agent-docs/code-conventions.md)）。
- 生成器不访问网络，不读取 `AdditionalFiles` 之外的文件。
- 同一源码与参数产出逐字节相同的知识清单。
