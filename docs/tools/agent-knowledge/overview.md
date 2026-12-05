# Agent 知识抽取

知识抽取是 [Agent 文档工具链](../architecture.md)的第 ① 阶段：把 [AtomUI Agent 文档标准](../../reference/agent-docs/overview.md)
规定的代码来源知识（[知识模型](../../reference/agent-docs/knowledge-model.md) K1–K28 中来源为「代码」的部分）从产品源码中抽取出来，
写成每个程序集一份的知识清单（[知识清单 schema](../../reference/agent-docs/knowledge-schema.md)）。

**抽取在工具进程中进行，不进入产品的编译过程。** 工具不向产品安装任何 Source Generator、Analyzer、MSBuild 属性或构建目标；
产品的日常构建、IDE 与正式打包不受任何影响，程序集中也不含任何知识数据。

> **现状**：现有代码把抽取逻辑实现为产品编译内的 Source Generator（`AtomUI.Tools.Agent.SourceGeneration`），并配有 buildTransitive
> 构建集成。按本文改为工具侧宿主是[架构文档 · 现状与迁移](../architecture.md)的第 1、2 步；贡献者、符号解析与规范检查的实现可以直接迁入。

## 组成

```text
AtomUI.Tools
 ├─ AtomUI.Tools.Agent.Annotations     导出声明特性。生态项目唯一需要引用的包，只在编译期存在
 ├─ AtomUI.Tools.Agent.Knowledge       知识模型、确定性序列化与读取（知识清单、token-values.json、产品知识包）
 ├─ AtomUI.Tools.Agent.Extraction      抽取逻辑：Avalonia 通用抽取器、主题体系抽取器、ATOMUIAGENT 规范检查、插件接口
 └─ AtomUI.Tools.Agent.Docs            工具 atomui-agent-docs：extract（加载项目并抽取）、tokens、i18n 以及合并、渲染、发布

定义主题体系的产品（如 AtomUI.Core）
 └─ 按主题知识契约声明角色映射与 Token 快照入口

各生态项目仓库
 └─ 引用 Annotations，编写 Properties/LLMsExports.cs 与 agent.config.json；存在专属概念时可提供抽取插件（可选）
```

| 项目 | 形态 | 职责 |
| --- | --- | --- |
| `AtomUI.Tools.Agent.Annotations` | NuGet，netstandard2.0 | 导出声明特性（`LLMsExport`、`LLMsExportDataTypes`、`LLMsExclude`，程序集级），全部 `[Conditional("ATOMUI_AGENT_KNOWLEDGE")]`；规范见 [LLMs 导出声明规范](../../reference/agent-docs/llms-exports.md) |
| `AtomUI.Tools.Agent.Knowledge` | NuGet，netstandard2.0；net10.0 | 知识模型与确定性 JSON 写出；net10.0 目标提供读取与 schema 版本校验（AOT 与裁剪兼容），供 `atomui-agent-docs`、AtomUI.Cli、MCP 使用 |
| `AtomUI.Tools.Agent.Extraction` | 类库，随工具分发；另发布 NuGet 供产品抽取插件引用 | 抽取器与规范检查。只依赖 Roslyn 的 `Compilation` 与符号，不是 Source Generator |
| `AtomUI.Tools.Agent.Docs` | dotnet tool `atomui-agent-docs`（net10.0） | 本文涉及的子命令：`extract`、`tokens`、`i18n sync` / `i18n check` |

## extract：加载与抽取

```text
atomui-agent-docs extract <仓库根> [--work-dir <目录>] [--project <路径>]... [--target-framework <tfm>]
```

1. **读取声明**：从 `docs/agent/agent.config.json` 取得要加载的解决方案或项目、目标框架、各产品包含的程序集、主题 AXAML 的位置与抽取插件
   （字段见[叙述文档契约 · agent.config.json](../../reference/agent-docs/narrative-contract.md)）。
2. **加载项目**：用 MSBuildWorkspace 加载。工作区按产品项目自己的 MSBuild 定义解析引用、编译符号与源文件，并在工具进程内运行
   产品引用的 Source Generator，得到包含生成代码的完整 `Compilation`。加载过程报告的任何失败都作为错误，不静默继续。
3. **调整解析选项**：额外定义预处理符号 `ATOMUI_AGENT_KNOWLEDGE`，使 `Properties/LLMsExports.cs` 中的声明特性参与语义分析；
   文档注释模式设为解析，使源码中的 XML 注释可读，不要求产品开启 `GenerateDocumentationFile`。
4. **抽取**：对属于某个产品的每个程序集，依次运行 Avalonia 通用抽取器、主题体系抽取器、产品抽取插件。
5. **规范检查**：运行 `ATOMUIAGENT` 规则，按 `agent.config.json` 的 `ruleSeverity` 决定警告或错误；有错误时退出码非零。
6. **写出**：`<工作目录>/knowledge/<Assembly>.knowledge.json`。工作目录默认是仓库根下的 `.agent-docs/`，应加入 `.gitignore`。

成员说明的来源：

| 符号 | 说明来源 |
| --- | --- |
| 产品自己的源码符号 | 源码中的 XML 注释 |
| 引用程序集中的符号（如 Avalonia） | 引用程序集旁的同名 `.xml`（由工作区自动提供）；不存在时没有说明 |
| 其他生态产品的符号 | 同上；页面另经知识包的 `externalTypes` 链接到依赖产品对应版本的条目 |

## 主题知识的识别方式

主题体系抽取器的识别规则、定义方的角色映射声明与 Token 快照入口全部由
[主题知识契约](../../reference/agent-docs/theme-contract.md)拥有，本文不复述。实现要点：

- 抽取器从当前编译及其引用程序集的 `AssemblyMetadataAttribute` 中读取 `AtomUIAgent.Theme.*` 映射；找不到映射时
  不产出 K24、K25 与主题来源默认值，也不报错（产品没有主题体系）。
- 主题相关的枚举、标记扩展与样式类型常常由产品自己的 Source Generator 生成。它们只存在于包含生成代码的完整编译中，
  这是抽取必须在工具侧加载完整项目、而不能作为产品编译内的另一个 Source Generator 运行的原因之一。
- 主题 AXAML 由工具按 `agent.config.json` 声明的位置直接读取。
- 抽取代码不引用任何生态项目，源码中不出现生态项目的类型名、命名空间或标记扩展名；测试用合成的主题体系 fixture（自带角色映射）。

## 扩展点（产品抽取插件，可选）

```csharp
namespace AtomUI.Tools.Agent.Extraction;

public interface IKnowledgeContributor
{
    string Id { get; }
    void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge);
}
```

- 插件是引用 `AtomUI.Tools.Agent.Extraction` 的普通类库，在 `agent.config.json` 的 `extractionPlugins` 中声明，由工具在抽取时加载。
  它不被任何产品项目引用，不进入产品的编译。
- 工具先运行全部内置抽取器，再按声明顺序运行插件。
- 插件在同一 `KnowledgeBuilder` 上追加知识，不能删除或改写内置抽取器产出的条目；产品专属概念只能写入
  `extensions`，并在同一份知识清单中写出对应的 `extensionDescriptors`（见[知识清单 schema](../../reference/agent-docs/knowledge-schema.md)）。
- 知识清单的 `extractor` 字段记录内置抽取算法程序集（`AtomUI.Tools.Agent.Extraction`）的名称与版本，而不是插件：同一版本号即同一套抽取算法。

## 职责边界

| 能力 | AtomUI.Tools | 产品抽取插件（可选） |
| --- | --- | --- |
| 知识模型、schema、序列化 | 唯一定义处 | 不得自定义格式；专属概念只写入 `extensions` 并提供扩展描述 |
| 项目加载、抽取管线、确定性 | 提供 | 不涉及 |
| Avalonia 通用知识与主题体系知识 | 一套算法 | 不得复制或改写 |
| Token 数值计算 | `tokens` 调用定义方声明的快照入口 | 不涉及 |
| 规范检查 | 提供 | 可增加产品专属规则（诊断前缀使用本产品前缀） |
| 本标准之外的专属概念 | 提供扩展点 | 只实现这一部分 |

生态通用的概念需要新增字段时，修改知识模型并按 schema 版本规则发布；产品专属概念走 `extensions`。需要专门
页面形态的概念必须进入知识模型（新增 K 编号），不得借扩展实现。

## 产品接入

```xml
<!-- 产品项目唯一需要的引用：只含特性，编译后不留痕迹 -->
<PackageReference Include="AtomUI.Tools.Agent.Annotations" PrivateAssets="all" />
```

- 在需要导出的程序集中编写 `Properties/LLMsExports.cs`；定义主题体系的程序集另按主题知识契约声明角色映射。
- 在仓库中编写 `docs/agent/agent.config.json`。
- 不需要引用任何抽取组件，不需要设置任何 MSBuild 属性，不需要专门的构建配置。

## tokens：Token 数值

入口的声明方式、方法签名与输出格式由[主题知识契约](../../reference/agent-docs/theme-contract.md#token-快照入口)拥有。
`tokens` 子命令从产品**常规构建输出**的程序集及其引用程序集的元数据中找到 `AtomUIAgent.Theme.TokenSnapshotProvider`，
在独立进程中加载并调用，校验输出后写入 `<工作目录>/token-values.json`。它不依赖任何生态项目的类型，也不解释取值组合的维度。
这是整条管线中唯一执行产品代码的步骤；它使用的构建输出与产品平时的构建完全相同。

## 消费方

- `atomui-agent-docs` 的合并阶段：从工作目录读取 `*.knowledge.json` 与 `token-values.json`，与叙述、示例、译文合并为产品知识包。
- AtomUI.Cli / MCP：读取合并后的产品知识包（不直接读知识清单），取代其原有基于正则的源码分析管线，并提供用法校验；见
  [Agent 文档工具链架构 · 与 AtomUI.Cli 的结合](../architecture.md)。

## 维护不变量

- 抽取只在工具进程中运行；本仓库不向产品分发任何 Source Generator、Analyzer、MSBuild 属性或构建目标。
- 知识模型、Avalonia 通用抽取与主题体系抽取只存在于本仓库；产品抽取插件不得复制或改写。
- 抽取代码与工具不出现任何生态项目的类型名、命名空间或路径；生态项目的概念只经标准定义的声明获取。
- 知识清单只描述 `LLMsExport` 导出的组件、导出的数据类型及其 `public`、未被 `LLMsExclude` 排除的成员；不包含 K27 所列的内部实现。
- 沿基类链继承自外部程序集（如 Avalonia）的成员只收 Avalonia 属性与路由事件，不收纯 CLR 成员（见[代码侧约定](../../reference/agent-docs/code-conventions.md)）。
- `extract` 不访问网络，不执行产品代码，只读产品仓库，只写工作目录。
- 同一源码与参数产出逐字节相同的知识清单。
