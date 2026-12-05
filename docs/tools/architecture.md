# Agent 文档工具链架构

AtomUI.Tools 为 AtomUI 生态的每个产品提供同一条 Agent 文档管线：由工具对产品源码做语义分析、抽取硬事实，与人写的叙述、
示例和译文合并为**产品知识包**，再渲染为符合 [llms.txt 标准](https://llmstxt.org/) 的文档，发布到 Agent 文档库等目标。

本文拥有管线的整体结构：架构原则、阶段划分、阶段间产物、生成管线分层、条目模型、扩展点、抽取的执行方式、工具与项目划分、
发布目标、跨产品依赖、版本、校验分层，以及跨工具的维护不变量。以下内容不属于本文，只链接不复述：

| 内容 | 所有者 |
| --- | --- |
| 向 Agent 提供哪些知识、各自的来源与形态 | [AtomUI Agent 文档标准](../reference/agent-docs/overview.md)、[知识模型](../reference/agent-docs/knowledge-model.md) |
| 标准版本、产品声明、合规等级 | [标准版本与合规等级](../reference/agent-docs/conformance.md) |
| 主题角色映射、Token 快照入口与 `token-values.json` | [主题知识契约](../reference/agent-docs/theme-contract.md) |
| 知识清单字段 | [知识清单 schema](../reference/agent-docs/knowledge-schema.md) |
| 产品知识包字段 | [产品知识包 schema](../reference/agent-docs/bundle-schema.md) |
| 叙述目录、示例工程、译文 | [叙述文档契约](../reference/agent-docs/narrative-contract.md) |
| 页面章节 | [生成页面模板](../reference/agent-docs/page-template.md) |
| Agent 文档库目录、manifest、消费规则 | [Agent 文档库布局](../reference/llms/repository-layout.md)、[manifest schema](../reference/llms/manifest-schema.md)、[消费契约](../reference/llms/consumer-contract.md) |
| 单个工具的命令、参数、内部模块与诊断 | [Agent 文档工具](agent-docs/overview.md)、[Agent 知识抽取](agent-docs/extraction.md) |

本文描述目标架构。各组成部分的实现状态见「现状与迁移」；工具文档与本文不一致之处，在对应阶段落地时同步修订。

## 架构原则

1. **不与任何生态项目紧耦合**。工具在理论上能为任何 AtomUI 生态项目生成 AI 文档。
   - .NET 与 Avalonia 是平台，工具可以直接识别平台类型；AtomUI、AtomUI.Core 等生态项目不是平台。
   - 工具代码中不出现任何生态项目的类型名、命名空间、标记扩展名或目录约定；生态项目的概念（如主题体系）
     由标准定义角色，产品用声明把自己的类型映射到角色（[主题知识契约](../reference/agent-docs/theme-contract.md)）。
   - 输出位置（Agent 文档库根、包内文档目录）都是参数，工具不假定具体仓库。
   - **不干扰生态项目的编译**：整条管线都运行在工具进程中。工具不向产品的编译过程注入任何 Source Generator、Analyzer、
     MSBuild 属性或构建目标；产品的日常构建、IDE 体验与正式打包和没有接入时完全一样。
2. **本项目制定规范，生态项目遵守**。规范的目的是让工具高效、准确地生成 AI 文档。
   - 工具从产品获取信息只有标准定义的入口：导出声明与主题角色映射、仓库级声明 `docs/agent/agent.config.json`
     及其中各产品的叙述根与示例工程（[标准版本与合规等级 · 总则](../reference/agent-docs/conformance.md)）。
   - 规范可机器检查：抽取期规则、合并期与渲染期校验都由工具按标准执行；产品按合规等级 L1–L3 渐进达标。
   - 产品偏离规范时，修改的是产品，不是工具。
3. **生成物要考虑版本**。
   - 每个产品版本的知识以产品知识包不可变地保存；`since`、弃用与迁移由版本间比对得出。
   - 每份产物记录产品版本，以及生成它的标准、契约、抽取器与工具版本。
   - 标准本身有版本，产品声明遵守的版本，工具声明支持的范围（见「版本」）。

其他设计目标：

- **硬事实只有一个来源**：类型、成员、默认值、伪类、Semantic Part、Token 只在抽取阶段从代码的语义模型得出；后续阶段只引用，不重新推导。
- **一份中间产物，多个出口**：Agent 文档库页面、包内离线文档、CLI/MCP 查询都从同一份产品知识包派生，彼此不会不一致。

## 总体结构

```text
产品仓库输入                                     阶段（AtomUI.Tools 提供）
──────────────────────────────────────────────────────────────────────────────────────
源码 + Properties/LLMsExports.cs（导出声明、主题角色映射）+ 主题 AXAML + XML 注释
  │ ① 抽取：atomui-agent-docs extract 在工具进程中加载产品项目（含产品自己的生成器产出），
  │    做语义分析并执行规范检查；不参与、不改变产品的编译
  ▼
<工作目录>/knowledge/<Assembly>.knowledge.json                  每程序集一份，只有事实
  │ ② Token 计算：独立进程加载产品的常规构建输出，调用定义方声明的 Token 快照入口
  ▼
<工作目录>/token-values.json                                    各取值组合下的 Token 数值
  │ ③ 合并  ← 知识清单 + token-values.json
  │        ← agent.config.json（产品划分：每个产品包含哪些程序集）
  │        ← 产品叙述根（叙述、产品指南、规则、i18n/*.xlf 成员译文）
  │        ← 产品示例工程（示例源码）
  │        ← Agent 文档库：本产品历史版本知识包、依赖产品知识包（只读）
  ▼
产品知识包（一个产品版本一份，语言无关，含全部语言文本；仓库声明多个产品时每个产品各一份）
  │ ④ 渲染：按页面模板生成内存文件集
  ▼
页面文件集：各层 llms.txt、组件页、语义页、指南页、聚合文件、manifest
  │ ⑤ 发布
  ├─▶ Agent 文档库 <Product>/<version>/（页面 + bundle.json）──── 官网、按 URL 读取的 Agent、AtomUICli / MCP
  └─▶ 承载包内 agent/ 目录（后续）────────────────────────── 本地 Agent，版本随项目引用自动对齐
```

## 阶段与产物

| 阶段 | 输入 | 输出 | 执行者 | 约束 |
| --- | --- | --- | --- | --- |
| ① 抽取 | 产品项目（源码、导出声明、XML 注释、引用程序集及其旁的 `.xml`）、主题 AXAML | 每程序集知识清单；规范检查诊断 | `atomui-agent-docs extract` | 在工具进程中运行；不执行产品代码；不改变产品的构建 |
| ② Token 计算 | 已验证的常规构建输出及其运行时依赖 | 各产品的 `token-values.json` 与来源凭据 | `atomui-agent-docs tokens` | 唯一执行产品代码的阶段，独立进程 |
| ③ 合并 | 知识清单、各产品 Token 快照、叙述、示例、译文、Agent 文档库（只读） | 产品知识包 | `atomui-agent-docs bundle` | 不解析 C# 源码与主题 AXAML；按产品声明的合规等级校验 |
| ④ 渲染 | 产品知识包 | 页面文件集（内存） | Render 层 | 纯函数，与发布目标无关 |
| ⑤ 发布 | 页面文件集、产品知识包 | Agent 文档库版本目录与入口；包内文档目录 | Publish 层 | 唯一写目标的阶段 |

①② 的产物以文件形式留在工具的工作目录（默认仓库根下 `.agent-docs/`，不纳入版本控制）；③④⑤ 在一次命令内以内存对象传递，任一阶段有诊断即失败，
失败时不写任何目标。仓库声明多个产品时，③④⑤ 按产品间依赖顺序对每个产品各执行一次，先生成的知识包对后生成的产品可见。

## 产品知识包

产品知识包是管线的核心中间产物，也是程序消费方唯一的结构化输入。

知识清单按程序集切分、只含事实；叙述、示例、译文、`since` 与跨产品链接要到合并阶段才能确定。如果 CLI/MCP
直接读知识清单，就必须各自再实现一遍合并，产生第二份合并逻辑。因此合并只在 ③ 发生一次，结果以知识包落盘。
下表概括知识包的组成，字段级契约见[产品知识包 schema](../reference/agent-docs/bundle-schema.md)。

| 组成 | 来源 |
| --- | --- |
| 来源信息 | 产品版本、源提交、标准版本、合规等级、抽取器与工具版本 |
| 产品身份、语言、分组标题、承载包 | `agent.config.json`，以及知识清单的 `assembly` |
| 程序集、包与依赖 | 知识清单的 `assembly`、`dependencies`；依赖解析到 Agent 文档库中被依赖产品的具体版本 |
| 条目：组件、数据类型、枚举、全局与组件 Token、独立 Token 集 | 合并各程序集知识清单，附加有效的 XLIFF 译文和各产品快照中的 Token 数值 |
| 版本信息 | `obsolete` 取自知识清单；`since` 由本产品历史版本知识包比对得出 |
| 叙述 | 组件叙述与产品指南解析为结构化章节；反引号标识符已解析为条目 ID |
| 示例 | 产品示例工程中按示例 ID 提取的源码与各语言标题 |
| 规则 | `rules.md` 中带 ID 的规则 |
| 扩展 | 产品抽取插件写入的 `extensions` 及其描述（见「扩展点」） |

- **存放**：Agent 文档库 `<Product>/<version>/bundle.json`，登记在版本级 manifest，随版本目录一起不可变。
- **确定性**：同一输入产出逐字节相同的知识包，不含生成时间。
- **读取**：`AtomUI.Tools.Agent.Knowledge` 的 net10.0 目标提供知识包读取与 schema 版本校验，渲染层、AtomUICli 与 MCP 共用。

## 生成管线分层

③④⑤ 在同一工具内分层实现，依赖单向：

```text
Input（读取与合并）→ Model（知识包与页面模型）→ Render（内存文件集）→ Publish（写目标）
                                                       └────────→ Verify（校验内存文件集与目标）
```

| 层 | 职责 | 约束 |
| --- | --- | --- |
| Input | 读取知识清单、叙述、示例、译文与库内知识包，合并为产品知识包；执行合并期校验 | 只读；不解析 C# 源码与主题 AXAML，这些事实由 ① 提供 |
| Model | 类型化、与语言无关的知识包，以及按页面组织的页面模型 | 不保存已渲染的 Markdown |
| Render | 每种页面一个渲染器，把模型渲染为内存文件集 | 纯函数；链接一律是版本目录内的相对路径，同一文件集可发布到任何目标 |
| Publish | 把文件集与知识包写入目标：Agent 文档库（版本目录、清理、产品入口与库根入口重建）、包内文档目录 | 唯一写盘层 |
| Verify | 渲染期与发布期校验（见「校验分层」） | 不修改文件 |

从 [P1 LLMS 文档生成器](../developments/specs/2026-12-05-p1-generator-archive.md) 迁入的能力：

- **保留并迁入**：版本解析与 latest 计算、库路径规则、清理边界判定（`GeneratedPathRules`）、产品入口与库根入口重建、
  三级 manifest 与哈希、`verify` 的结构检查与逐字节比对、内置语言表。这些属于 Agent 文档库契约本身，与输入形态无关。
- **替换**：控件文档发现、源文档读取、对主题 AXAML / Gallery / C# 源码的启发式解析、以预渲染 Markdown 为字段的控件模型、
  控件页与语义页的写出。原因：
  - 事实改由 ① 用 Roslyn 语义模型抽取，文本启发式解析既重复又不可靠；
  - 预渲染模型无法输出结构化产物，也无法做标识符引用校验；
  - `aot`、`source` 等章节面向库内部维护，不属于 Agent 文档的服务任务，且与 K27 冲突。
- 语义页的抽象模板结构（K28）改由 ① 的主题体系抽取器从 ControlTheme AXAML 产出。

## 条目模型

页面以导出种类（`LLMsExportKind`）为单位组织，而不是只有控件：

| 种类 | 页面 |
| --- | --- |
| `Control` | 组件页 + 语义页 |
| `Item` | 并入所属控件的组件页（叙述 frontmatter `components` 声明归属） |
| `Service` | 服务页：入口、方法与静态成员、示例、注意事项 |
| `Helper` | 产品 API 页：附加属性与静态辅助方法按类型分组 |
| 数据类型、枚举 | 在引用它的页面内展开，同时进入语义聚合 |

- 产品指南页（`setup`、`theming`、`rules`、`migration-<version>`）对所有产品适用。
- 有全局 Token、未关联组件的 Token 集或为依赖产品提供 Token 取值时生成 Token 页；以 Token 为主、几乎不导出组件的产品
  （如设计语言类产品）主要由 Token 页与产品指南页组成。
- 各类页面的生成条件、位置与章节契约见[生成页面模板](../reference/agent-docs/page-template.md)。

## 扩展点

| 扩展点 | 产品可以做 | 产品不得做 |
| --- | --- | --- |
| `Properties/LLMsExports.cs` | 决定导出范围、种类、分类、分组、数据类型与排除；定义主题体系的产品声明主题角色映射与 Token 快照入口 | — |
| 产品叙述根 | 编写叙述、指南、规则、迁移说明与译文 | 复述知识清单中的硬事实 |
| `agent.config.json` | 仓库级：标准版本、源仓库标识；每个产品的身份、所含程序集、叙述根、示例工程、语言、合规等级、可见性、承载包、分组标题 | 改变页面结构 |
| 产品抽取插件（实现 `IKnowledgeContributor` 的类库，在 `agent.config.json` 中声明，由工具加载） | 抽取产品专属概念，写入 `extensions` | 修改或复制基础抽取结果，改写 Token 算法；插件不进入产品的编译 |

`extensions` 规则：

- 知识清单的文档级与条目级各有一个 `extensions` 对象，键为产品命名空间（如 `atomui.charts`），值为 JSON 对象。
- 产品抽取插件必须在同一份知识清单中写出该命名空间的扩展描述：字段名、类型、各语言标题。合并阶段按描述校验，缺描述即失败。
- 渲染器不认识产品概念，只按扩展描述把扩展渲染为页面末尾的通用章节（键值表或列表）。
- 需要专门页面形态的概念，必须先进入知识模型（新增 K 编号）并由工具内置的抽取器抽取，不得借扩展实现。

## 抽取的执行方式

抽取完全在工具进程中进行，与产品的编译过程无关：

- **加载**：`atomui-agent-docs extract` 用 MSBuildWorkspace 加载 `agent.config.json` 声明的解决方案或项目，得到与真实构建一致的
  引用、编译符号与源文件，并在工具进程内运行产品自己的 Source Generator，因此生成的类型（如主题相关的枚举与样式类型）同样可见。
- **声明可见**：工具在解析时额外定义 `ATOMUI_AGENT_KNOWLEDGE`，使 `Properties/LLMsExports.cs` 中的导出声明参与语义分析；
  产品自己的构建从不定义它，声明特性不进入任何程序集。
- **规范检查**：`ATOMUIAGENT` 规则由工具在抽取时执行并报告，不作为 Analyzer 安装到产品中。
- **成员说明**：产品自有符号的 XML 注释直接从源码读取，不要求产品开启 `GenerateDocumentationFile`；引用程序集的说明取自其旁的
  `.xml`（存在时）。生态依赖没有随包 `.xml` 时，继承成员在页面中只列名称并链接到依赖产品的条目。
- **产品只需要**：以 `PrivateAssets="all"` 引用只含特性的 `AtomUI.Tools.Agent.Annotations`，以及仓库中的声明与叙述文件。
  不引用任何抽取组件，没有开关，没有专门的「知识构建」，程序集中不含任何知识数据。
- **执行产品代码只在 ②**：Token 计算在独立进程中加载产品的常规构建输出并调用快照入口；其余阶段只读文件。
- **流水线顺序**：准备还原产物 → `extract` → `tokens capture` 捕获常规构建或复用有效凭据 → `tokens` → `generate`（合并、渲染、发布）。
  启用包内文档时，打包步骤把 ⑤ 输出的包内文件集打入承载包。`extract` 不依赖构建输出，可以与常规构建并行。

## 工具与项目划分

| 项目 | 形态 | 职责 |
| --- | --- | --- |
| `AtomUI.Tools.Agent.Annotations` | NuGet，netstandard2.0 | 导出声明特性；生态项目唯一需要引用的包，只在编译期存在 |
| `AtomUI.Tools.Agent.Knowledge` | NuGet，net10.0 | 知识清单与产品知识包的模型、确定性写出；net10.0 目标提供读取与 schema 校验，AOT 与裁剪兼容，供 `atomui-agent-docs` 与 AtomUI.Cli 使用 |
| `AtomUI.Tools.Agent.Extraction` | net10.0 类库，随工具分发；另发布 NuGet 供产品抽取插件引用 | ① 的抽取逻辑：Avalonia 通用抽取、主题体系抽取（按主题知识契约）、`ATOMUIAGENT` 规范检查。不是 Source Generator，不进入任何产品的编译 |
| `AtomUI.Tools.Agent.Docs` | dotnet tool，命令 `atomui-agent-docs` | ①②③④⑤ 与译文维护 |

`atomui-agent-docs` 的子命令（参数与诊断由工具文档拥有）：

| 子命令 | 作用 |
| --- | --- |
| `extract` | ① 加载产品项目，抽取知识清单并报告规范检查诊断 |
| `tokens` | ② Token 计算 |
| `i18n sync` / `i18n check` | 合并译文底稿；检查过期与缺失译文（`check` 同时是合并期校验的一部分） |
| `bundle` | 只执行 ③ 并输出知识包与合并期诊断，供产品本地检查叙述 |
| `plan` | 读取库根及登记的产品级 manifest，列出历史基准、依赖和最新归属所需的版本 manifest 与 `bundle.json`。待写目录和目录指纹单独交付 |
| `run` | 对一个或多个仓库依次执行 `extract`、`tokens`、`generate`、`verify`；多个仓库时按产品间依赖排序。本地开发机与 CI 都可使用 |
| `generate` / `verify` | ③④⑤：按 `agent.config.json` 中的产品逐个写入 Agent 文档库，或在内存重新生成并与库比对；可选只处理指定产品、输出包内文档文件集 |

`AtomUI.Tools.Agent.Docs` 承接抽取、译文、合并、渲染和本地发布。P1 工具已退役。
Agent 相关包使用 `AgentKnowledgeVersion` 管理版本。

## 发布目标与消费方

| 目标 | 内容 | 消费方 | 阶段 |
| --- | --- | --- | --- |
| Agent 文档库 | 页面文件集、`bundle.json`、三级 manifest | 官网、按 URL 读取的 Agent、AtomUICli / MCP（经消费契约） | 首期 |
| 包内文档 | 本版本的版本目录内容（页面、manifest、`bundle.json`，不含跨版本入口），写入承载包的 `agent/` 目录 | 本地 Agent 从 NuGet 全局包目录按项目引用的版本读取 | 后续 |
| design.md | 全局 Token 在各算法下的值 + 人写的设计原则与正反例 | AI 设计工具、Agent | 规划；须先在知识模型登记 |

- 包内文档的位置是 `<NuGet 全局包目录>/<承载包 ID 小写>/<version>/agent/llms.txt`，承载包由 `agent.config.json` 声明。
  版本目录本就自包含、只用相对链接，所以与 Agent 文档库使用同一份文件集；带上 `bundle.json` 使 CLI/MCP 可以完全离线、按项目引用的版本查询。
- AtomUI.Cli 与其 MCP server 只读产品知识包，结合方式见下节「与 AtomUI.Cli 的结合」。

## 生态接入与发布

- **与产品发版解耦**：文档生成是独立的流程。项目可以手动触发、随发版自动触发、在发版之后触发，或在本地直接运行工具，全部可选；
  它不是发版的必经步骤，失败也不影响发版。产品版本取自所检出源码的知识清单，因此可以随时为任意已发布的版本生成或补生成文档。
- **本地与 CI 两条路径**：维护者可以在开发机上用同一个工具为一个或多个生态项目生成文档，写入文档库的本地 clone 后提交并推送；
  CI 上则由可复用 workflow 完成。两条路径的校验与产出完全相同，可以混用。
- **每个生态项目一个 workflow（可选）**：需要自动化的生态项目在自己的仓库中，以发布标签引用本仓库的可复用 workflow
  `publish-agent-docs.yml`（或其底层的两个 composite action），锁定工具版本；生成结果统一推送到 Agent 文档库
  （AtomUI 生态实例为 `AtomUI/AtomUI.AgentDocs`）。
- **一个仓库，多个产品**：仓库在 `agent.config.json` 中声明全部产品与各自的程序集；一次运行生成全部产品版本，在同一个提交中推送。
  一个产品 ID 只能由一个仓库发布。
- **凭据集中**：推送凭据在组织级配置（推荐 GitHub App），生态项目仓库不各自配置 secret。
- **按需检出**：先检出库根及登记的产品级 manifest，再追加检出 `plan.readPaths`。在同一库提交上运行 `bundle --plan` 校验目录指纹及路径集合。发布阶段消费单独列出的 `writeDirectories`。

具体输入、步骤与并发重试见[发布流水线](agent-docs/publishing.md)；生态项目、本仓库与 AtomUI.Cli 的分工见
[三方分工与交互规范](../reference/agent-docs/collaboration.md)。

## 与 AtomUI.Cli 的结合

三方的完整分工、交互清单与架构图见[三方分工与交互规范](../reference/agent-docs/collaboration.md)；本节只说明与管线相关的部分。

AtomUI.Cli（`dotnet atomui`）是生态面向开发者与 Agent 的命令行入口，提供知识查询（`list`、`info`、`doc`、`demo`、`token`、
`semantic`、`package`、`changelog`）、项目分析（`doctor`、`usage`、`lint`、`migrate`）、MCP server 与 `setup` 等写入流程。
两者是生产方与消费方的关系：

| | AtomUI.Tools（生产方） | AtomUI.Cli（消费方） |
| --- | --- | --- |
| 职责 | 制定标准；抽取事实；合并为知识包；渲染页面；发布到 Agent 文档库 | 查询命令、MCP tools、项目分析、`setup` 写入入口提示词与 MCP 配置 |
| 契约 | 拥有知识包 schema、manifest、消费契约 | 拥有命令契约、错误码、输出 DTO、MCP 协议 |
| 代码依赖 | 不依赖 CLI | 引用 `AtomUI.Tools.Agent.Knowledge` 读取与校验知识包 |

- **数据来源**：CLI 只读知识包，按[消费契约](../reference/llms/consumer-contract.md)的来源顺序解析：包内文档 → 显式数据根
  （本地库或私有库）→ 本地缓存 → 远程库。CLI 原有的构建期源码分析管线（克隆 AtomUI 源码、以正则解析 C#、AXAML、Gallery
  与文档，生成编译进 CLI 的快照）随之退役；事实在生态中只抽取一次。
- **版本**：CLI 不内置任何产品版本的知识，按项目引用的版本选择知识包；CLI 与各产品各自发版。
- **能力边界**：Token 只提供各取值组合下的数值，不提供派生表达式（见[主题知识契约](../reference/agent-docs/theme-contract.md)）；
  `changelog` 由相邻版本知识包的差异与迁移指南构成，不收录发布说明原文。
- **产品 ID 与语言**：CLI 的短产品名使用产品在 `agent.config.json` 中声明的 `aliases`；CLI 面向用户的语言参数（`zh`）在读取时
  映射为 Agent 文档库的语言代码（`cn`）。
- **对本仓库的要求**：`AtomUI.Tools.Agent.Knowledge` 的 net10.0 目标标记并验证 AOT 与裁剪兼容（CLI 以 AOT 发布）；知识包 schema
  的不兼容变化须同步发布读取包新版本。

CLI 侧的数据层设计、命令映射与迁移步骤由 AtomUI.Cli 仓库 `docs/architecture/agent-docs-integration-design.md` 拥有。

## 跨产品依赖

- 知识包的 `dependencies` 解析为 Agent 文档库中被依赖产品的具体版本。继承自其他生态产品的成员（`declaredBy`）在有明确可移植 URL 时链接到对应页面，其他情况显示名称和已解析版本。
- 依赖解析需要从包 ID 找到产品，库级 manifest 为此登记各产品的包 ID（见 manifest schema 的 `packages`）。
- 版本解析沿用消费契约规则；找不到被依赖版本时保留已有名称和版本事实并输出警告。
- 被依赖产品（如 AtomUI）先发布对应版本，链接最准确；这是发布顺序上的建议，不是硬约束。

## 版本

| 方面 | 规则 | 所有者 |
| --- | --- | --- |
| 标准版本 | 标准整体一个版本号；产品在 `agent.config.json` 声明，工具声明支持范围，超出即失败 | [标准版本与合规等级](../reference/agent-docs/conformance.md) |
| 产品版本 | 取自知识清单，产品全部程序集版本必须一致；命令行参数只用于校验 | [Agent 文档库布局](../reference/llms/repository-layout.md) |
| 来源记录 | 知识清单记录标准与抽取器版本；版本级 manifest 与知识包记录标准、合规等级、抽取器、工具、源提交 | [知识清单 schema](../reference/agent-docs/knowledge-schema.md)、[manifest schema](../reference/llms/manifest-schema.md) |
| 版本比对 | `since` 以 SemVer 优先级低于当前版本的最高正式版为基准，多条版本线互不干扰 | Agent 文档库布局 |
| 内容与呈现 | 知识包不可变；渲染器升级后可从已发布版本自己的知识包重新渲染页面；知识包有缺陷时才强制重建 | Agent 文档库布局 |
| 格式版本 | 知识清单、主题知识契约、manifest 各有格式版本，与标准版本的对应关系集中登记 | 标准版本与合规等级 |

## 校验分层

| 阶段 | 校验 | 规则所有者 |
| --- | --- | --- |
| 抽取期 | 规则 `ATOMUIAGENT001`–`016`，由工具在抽取时执行 | [代码侧约定](../reference/agent-docs/code-conventions.md)、[LLMs 导出声明规范](../reference/agent-docs/llms-exports.md)、[主题知识契约](../reference/agent-docs/theme-contract.md) |
| 合并期 | 覆盖、必填、引用、示例、译文、规则、弃用、扩展描述 | [校验与验收](../reference/agent-docs/validation.md) 的生成期规则 |
| 渲染期 | llms.txt 结构、链接可达、生成标记、占位、禁匹 | [Agent 文档库布局](../reference/llms/repository-layout.md) |
| 发布期 | 版本不可变、manifest 一致、stale、入口与扫描重建一致 | Agent 文档库布局、[manifest schema](../reference/llms/manifest-schema.md) |
| 验收 | 任务评测 | 校验与验收 |

## 维护不变量

- 硬事实只在 ① 产生；③ 之后只引用、不推导；任何阶段都不得以正则或文本启发式解析 C# 源码与主题 AXAML。
- 产品知识包是程序消费方唯一的结构化输入；页面是它的派生物，程序不解析页面获取事实。
- 只有 ② 执行产品代码，且在独立进程中运行。
- 一次发布只写一个产品的一个版本目录及该产品与库根的入口；可以只读本产品历史版本与依赖产品的知识包，不得写入它们。
- 同一输入产出逐字节相同的结果，产物不含生成时间。
- 工具不访问网络（Agent 文档库以本地工作区提供），不执行 git 写操作；提交与推送由 CI workflow 或本地维护者完成。
- 产品只通过标准定义的入口接入（导出声明与主题角色映射、叙述目录与 `agent.config.json`、示例工程）；
  工具不含任何生态项目的类型名、命名空间、标记扩展名、路径或规则。
- 工具不向产品的编译过程注入任何 Source Generator、Analyzer、MSBuild 属性或构建目标；产品程序集中不含任何知识数据。
- 每份产物记录产品版本与生成它的标准、契约、抽取器和工具版本。
- 知识模型与抽取算法只存在于本仓库；产品抽取插件只追加 `extensions`。

## 现状与迁移

| 组成 | 现状 |
| --- | --- |
| ① 抽取逻辑（贡献者、符号解析、规范检查 001–012） | 已迁入 `AtomUI.Tools.Agent.Extraction`，由工具以完整 Roslyn 编译执行 |
| ① 工具侧宿主（MSBuildWorkspace 加载、`extract` 子命令） | 已实现，使用产品 SDK 与 MSBuildWorkspace 加载 |
| ① 主题体系抽取器（K16 主题来源、K24、K25 静态部分、K28 抽象模板结构）与规则 013–016 | 已纳入 `extract`，按主题知识契约输出静态事实 |
| ② `tokens` | 已实现普通构建留证、逐产品子进程执行及快照输出。真实 AtomUI.Core 入口随 S4 接入 |
| ③ 合并与产品知识包 | 已实现 `bundle` 和稀疏检出 `plan`，`plan --publish` 追加验收所需的历史页面路径 |
| ④⑤ | 已实现页面渲染、三级 manifest、显式重渲染和强制重建、本地发布事务及无 Token `run` |
| 译文维护 | `i18n sync` / `check` 已迁入 `atomui-agent-docs` |
| 工具合并 | 单一 `atomui-agent-docs` 命令；双产品含 Token 联调通过，进入 M7 完整演练 |
| 包内文档、design.md | 本地版本文件集可导出，实际打包分发和 design.md 待后续 |

迁移顺序：

1. **验证工具侧加载**：在 AtomUI 上验证 MSBuildWorkspace 能加载项目、能看到产品生成器产出的类型，并测量耗时。
2. **抽取宿主迁移**：建立 `AtomUI.Tools.Agent.Docs` 与 `extract` 子命令；现有贡献者与规范检查迁入 `AtomUI.Tools.Agent.Extraction`；
   删除 Source Generator 宿主、把 JSON 写成程序集常量的产物通道与 buildTransitive 构建集成。
3. **主题体系抽取器**：按主题知识契约实现 K16 主题来源、K24、K25 静态部分、K28 抽象模板结构与规则 013–016。
4. **产品知识包**：按知识包 schema 实现 Input 层，复用工具内的译文维护实现。
5. **渲染与发布层**：按页面模板重写渲染器，迁入 Agent 文档库发布层，删除 P1 读取层与控件模型，`agent.config.json` 接管 `llms.config.json` 的源侧职责。
6. **Token 计算**：与定义方（AtomUI.Core）的角色映射和快照入口配对实现。
7. **产品接入**：AtomUI 迁移；AtomUICli 改读产品知识包；任务评测；其他产品逐个接入。
8. **后续目标**：包内文档发布、design.md。

Reference 中的契约已按目标状态写定。每一步落地时只需修订工具文档中描述现状的部分；现行工具文档统一位于 `agent-docs/`。

## 风险

| 风险 | 缓解 |
| --- | --- |
| Agent 文档库体积随版本累积（每个版本一份知识包） | 知识包确定性紧凑写出；发布期报告体积，超过阈值再评估保留策略 |
| `since` 依赖库内历史：中途接入的产品，早期 API 的 `since` 都等于首个收录版本 | schema 已规定首个收录版本的语义；页面对首个收录版本不标注「新增于」 |
| 读取依赖产品的知识包，使发布有先后关系 | 找不到被依赖版本时降级并警告，不阻断发布 |
| MSBuildWorkspace 加载失败或与真实构建不一致（SDK 不匹配、多目标框架、产品生成器在工具进程内出错） | 迁移第 1 步先在 AtomUI 上验证；加载诊断一律作为错误报告，不静默继续；目标框架由 `agent.config.json` 指定；流水线用产品的 `global.json` 安装 SDK |
| 工具合并后无法单独发布生成器 | 合并逻辑与渲染本就同步演进；统一版本反而保证知识包与渲染器匹配 |
| `extensions` 被用来绕过知识模型 | 合并期强制要求扩展描述；需要专门页面形态的概念必须进入知识模型 |
