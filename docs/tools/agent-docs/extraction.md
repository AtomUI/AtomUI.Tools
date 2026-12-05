# Agent 知识抽取

知识抽取是 [Agent 文档工具链](../architecture.md)的第 ① 阶段：把 [AtomUI Agent 文档标准](../../reference/agent-docs/overview.md)
规定的代码来源知识（[知识模型](../../reference/agent-docs/knowledge-model.md) K1–K28 中来源为「代码」的部分）从产品源码中抽取出来，
写成每个程序集一份的知识清单（[知识清单 schema](../../reference/agent-docs/knowledge-schema.md)）。

**抽取在工具进程中进行，不进入产品的编译过程。** 工具不向产品安装任何 Source Generator、Analyzer、MSBuild 属性或构建目标；
产品的日常构建、IDE 与正式打包不受任何影响，程序集中也不含任何知识数据。

当前工具提供 `extract` 和 `i18n sync/check`。`extract` 支持通用与静态主题事实，包含 K16 主题来源、K24、K25 静态部分、K28 及规则 001–016。Token 数值计算见[架构迁移状态](../architecture.md#现状与迁移)。

## 组成

```text
AtomUI.Tools
 ├─ AtomUI.Tools.Agent.Annotations     导出声明特性。生态项目唯一需要引用的包，只在编译期存在
 ├─ AtomUI.Tools.Agent.Knowledge       知识模型、确定性序列化与读取（知识清单、token-values.json、产品知识包）
 ├─ AtomUI.Tools.Agent.Extraction      抽取逻辑：Avalonia 通用与主题抽取器、ATOMUIAGENT001–016、插件接口
 └─ AtomUI.Tools.Agent.Docs            atomui-agent-docs 命令：extract、i18n sync/check

定义主题体系的产品（如 AtomUI.Core）
 └─ 按主题知识契约声明角色映射与 Token 快照入口

各生态项目仓库
 └─ 引用 Annotations，编写 Properties/LLMsExports.cs 与 agent.config.json；存在专属概念时可提供抽取插件（可选）
```

| 项目 | 形态 | 职责 |
| --- | --- | --- |
| `AtomUI.Tools.Agent.Annotations` | NuGet，netstandard2.0 | 导出声明特性（`LLMsExport`、`LLMsExportDataTypes`、`LLMsExclude`，程序集级），全部 `[Conditional("ATOMUI_AGENT_KNOWLEDGE")]`；规范见 [LLMs 导出声明规范](../../reference/agent-docs/llms-exports.md) |
| `AtomUI.Tools.Agent.Knowledge` | NuGet，net10.0 | 知识模型、确定性 JSON 读写与 schema 校验，AOT 与裁剪兼容 |
| `AtomUI.Tools.Agent.Extraction` | 类库，net10.0，随工具分发并提供插件编译引用 | 抽取器和规范检查直接使用 Roslyn `Compilation` |
| `AtomUI.Tools.Agent.Docs` | dotnet tool `atomui-agent-docs`（net10.0） | 已提供 `extract`、`i18n sync` / `i18n check` |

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
4. **抽取**：对属于某个产品的每个程序集，运行 Avalonia 通用抽取器，再按配置顺序运行产品抽取插件。
5. **规范检查**：运行 `ATOMUIAGENT` 规则，按 `agent.config.json` 的 `ruleSeverity` 决定警告或错误；有错误时退出码非零。
6. **写出**：`<工作目录>/knowledge/<Assembly>.knowledge.json`。工作目录默认是仓库根下的 `.agent-docs/`，应加入 `.gitignore`。校验全部结果后再提交本轮清单。显式项目子集保留其他清单。

抽取使用产品仓库选定的 SDK 和 Release 配置。请先按产品的正常流程还原依赖。`--project` 和 `--work-dir` 的相对路径以产品仓库根为基准，命令行指定的项目和目标框架优先于配置。

成员说明的来源：

| 符号 | 说明来源 |
| --- | --- |
| 产品自己的源码符号 | 源码中的 XML 注释 |
| 引用程序集中的符号（如 Avalonia） | 引用程序集旁的同名 `.xml`（由工作区自动提供）；不存在时没有说明 |
| 其他生态产品的符号 | 同上；页面另经知识包的 `externalTypes` 链接到依赖产品对应版本的条目 |

## V0 真实产品验证

### 首轮与引用复验

2026-12-05 在 macOS arm64 上验证 `AtomUI.Desktop.Controls` 的 `Release/net10.0` 项目。工具仓库为 `release/1.0` 的 `7baa88a`，产品为 `release/6.0` 的 `e92123f32` 加工作区原有的 Avalonia 12.2.1 升级改动。宿主使用产品 `global.json` 选中的 .NET SDK `11.0.100` 和该 SDK 自带的 Roslyn Workspace。

临时探针用 MSBuildLocator 注册产品 SDK，再用 MSBuildWorkspace 加载项目。常规编译参考由同一项目的 `Compile` 目标采集 `ReferencePath` 和 `CscCommandLineArgs`，采集时跳过编译器执行。探针直接调用现有贡献者，并在同一个完整 Roslyn 编译中运行旧知识生成器作对照。另从该编译移除 755 份产品生成语法树，模拟旧知识生成器在常规编译中可见的输入。

| 验证项 | 实测结果 |
| --- | --- |
| 加载与引用 | **通过复验。** 加载 9 个项目，0 个工作区诊断、0 个编译错误。普通 Csc 和工作区各有 215 个引用，程序集名称一致。209 个外部引用的文件路径相同，另 6 个产品项目在工作区用源码编译引用，对应常规 Csc 的引用程序集。 |
| 产品生成类型 | **通过。** 获得 755 份生成文档，`ButtonTokenResourceExtension`、`ButtonTokenKey`、`TagIconStyle` 三个符号均定位到 Source Generator 输出。 |
| 声明可见性 | **内存验证通过。** 首轮产品工作区尚无导出声明。在同一真实编译中加入 Button、Tag 两个内存声明后，`Assembly.GetAttributes()` 在定义符号前后均可见 2 条声明。磁盘声明的实测见下节。 |
| XML 注释 | **通过。** `Button` 源码注释为 920 字符，`ContentControl.Content` 和 `TemplatedControl.Template` 分别读取到 170 和 212 字符。两处 Avalonia 注释均来自被引用实现程序集旁的 `Avalonia.Controls.xml`。 |
| 现有抽取逻辑 | **同输入一致，旧宿主输入存在一项差异。** 10 个现有贡献者产出 2 个组件、171 个属性、78 个事件。两次探针和在相同完整编译中运行的旧生成器均产出同一份 144,258 字节的 JSON。按旧宿主可见输入复算时，唯一结构差异是完整编译额外收录了产品生成代码引入的 `AtomUI.Theme.Styling` XML 命名空间。 |
| 耗时与内存 | **已记录。** 两次进程总耗时分别为 28.45 秒和 31.85 秒，打开项目耗时 7.33–8.19 秒，获取含生成代码的编译耗时 15.86–16.85 秒，直接抽取耗时 0.42–0.55 秒。探针进程峰值 RSS 约 865–871 MiB。 |

首轮普通编译参数多出 4 个与 Debug 诊断包相关的引用。复验重新采集普通编译引用，并独立用关闭包资产缓存的 Csc 参数核对，两者均为 215 个引用。复验前后控件项目和核心项目的资产文件哈希一致。首轮差异与复验结果均保留在本地原始记录 `.artifacts/verification/v0/2026-12-05-7baa88a-e92123f32/evidence.log`。

### 磁盘声明与公开命名空间复验

**`AtomUI.Theme.Styling` 纳入对外知识。** 产品的 Semantic Part StyleType 契约将这个 CLR 命名空间映射到现有的 `https://atomui.net`，Tag Gallery 使用 `<atom:TagIconStyle>` 定制图标。复验在产品普通编译发出的 DLL 中确认 `TagIconStyle` 为公开类型，并且包含一条该 XML 映射。因此该映射进入 [K4 命名空间清单](../../reference/agent-docs/knowledge-schema.md#顶层)，具体公开样式入口按 K24 记在部件的 `styleType`。

继续使用产品当前工作区和 `Release/net10.0` 配置。准备期间产品工作区有额外改动，经核对，其写入时间早于本轮常规编译参数采集。将 Button、Tag 的程序集级声明作为真实 `Properties/LLMsExports.cs` 放入控件项目，通过隔离的 NuGet 还原给该项目引用本地 `AtomUI.Tools.Agent.Annotations` 1.0.3（`PrivateAssets="all"`）。MSBuild 和 Workspace 都从磁盘加载该文件。普通编译使用产品自身的解析选项，抽取对照只在工具端追加 `ATOMUI_AGENT_KNOWLEDGE`。

| 验证项 | 收尾复验 |
| --- | --- |
| 加载与引用 | 9 个项目，0 个工作区诊断、0 个编译错误。216 项引用与普通 Csc 对应，包括 210 个路径一致的外部引用与 6 个名称一致的项目引用。 |
| 产品生成类型与 XML | 获得 755 份生成文档，三类预选的生成类型均可解析。Button 和 Avalonia `ContentControl.Content` 注释分别读取到 920 和 170 字符。 |
| 磁盘声明 | 两条声明均绑定到真实产品类型，Button 和 Tag 均进入知识清单。普通编译发出的 DLL 保留公开样式及 XML 映射，程序集元数据中有 0 条 `LLMsExport` 声明。 |
| 新旧结果 | 同一完整编译上的清单逐字节一致。模拟旧宿主的可见输入时，唯一结构变化仍是现已确认的公开 XML 映射。输出为 144,258 字节，SHA-256 与首轮相同。 |
| 耗时与内存 | 本轮打开项目 7.21 秒，获取普通编译 22.08 秒，追加符号后获取编译 3.92 秒，新旧清单对照 0.34 秒。含普通 DLL 发出及元数据检查的进程总耗时 44.37 秒，峰值 RSS 约 1,240 MiB。 |

**阶段结论：** V0 六项通过，M2 的 V0 前置已满足。M2 开工同时依赖 M1 模型对齐的验收。本次实测为单产品工作区中的一个控件项目、目标框架和配置，临时导出文件与试验引用已清理。收尾复验原始输出与首轮证据保存在同一日志。

## 主题知识的识别方式

主题体系抽取器的识别规则、定义方的角色映射声明与 Token 快照入口全部由
[主题知识契约](../../reference/agent-docs/theme-contract.md)拥有，本文不复述。实现要点：

- 抽取器从当前编译及其引用程序集的 `AssemblyMetadataAttribute` 中读取 `AtomUIAgent.Theme.*` 映射；找不到映射时
  不产出 K24、K25 与主题来源默认值，也不报错（产品没有主题体系）。
- 主题相关的枚举、标记扩展与样式类型常常由产品自己的 Source Generator 生成。它们只存在于包含生成代码的完整编译中，
  这是抽取必须在工具侧加载完整项目、而不能作为产品编译内的另一个 Source Generator 运行的原因之一。
- 主题 AXAML 由工具按产品的 `themeFiles` 声明读取。缺省时读取该产品所属项目的 `**/Themes/**/*.axaml`，显式空数组表示没有主题文件输入。
- K28 从目标类型一致的默认 ControlTheme 抽取模板。每个模板最多 **16 层、256 个节点**，根计第 1 层和 1 个节点。按 AXAML 子节点顺序保留，发生省略时在最近保留的父节点写 `truncated: true`。恰好达到上限且无遗漏时保持原结构。
- 无关联组件的组件 Token 集写入可选的 `standaloneControlTokens`，由 M4 合并时按 Token 集文档注释 ID 对接。角色契约版本不受支持时，丢弃该映射并报告 013，退出行为沿用 `ruleSeverity`。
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
- 抽取前按常规 Release 配置构建插件项目，工具加载该项目评估得到的 `TargetPath`。插件通过 `KnowledgeBuilder` 的
  `AddExtensionDescriptor`、`AddDocumentExtension` 和 `AddComponentExtension` 写入扩展（见[知识清单 schema](../../reference/agent-docs/knowledge-schema.md)）。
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

## tokens：Token 数值（规划）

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
- `extract` 使用已有还原资产，只写自己的工作目录。它通过 Roslyn 分析产品运行时程序集及源码，并在工具侧运行产品声明的生成器与抽取插件。
- 同一源码与参数产出逐字节相同的知识清单。
